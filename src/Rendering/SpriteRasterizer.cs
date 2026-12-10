using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

// Flatten the connected triangle mesh into a single premultiplied bitmap for WPF composition.
internal sealed class SpriteRasterizer
{
    private const uint ColorLanes = 0x00ff00ff;
    private readonly int rowLength, width, height, textureWidth, textureHeight;
    private readonly double resolution;
    private readonly Rect stage;
    private readonly WriteableBitmap bitmap;
    private readonly Point[] textureCoordinates;
    private readonly int[] source, pixels;
    private Int32Rect coverage, pendingUpload;

    internal Point[] Vertices { get; }
    internal ImageDrawing Drawing { get; }
    internal Int32Rect UpdatedPixels { get; private set; }

    internal SpriteRasterizer(RigArtwork.Plate plate, Point[] bindVertices, int rowLength, Rect stage, double resolution)
    {
        this.rowLength = rowLength;
        this.resolution = resolution;
        var sprite = new FormatConvertedBitmap(plate.Image, PixelFormats.Pbgra32, null, 0);
        int originalWidth = sprite.PixelWidth;
        int originalHeight = sprite.PixelHeight;
        var texels = new int[originalWidth * originalHeight];
        sprite.CopyPixels(texels, originalWidth * 4, 0);
        int sampleWidth = originalWidth, sampleHeight = originalHeight;
        double texelScale = 1.0;
        // Average premultiplied texels before minification to improve cache locality and preserve thin lines.
        double sourceDensity = Math.Min(originalWidth / plate.Bounds.Width, originalHeight / plate.Bounds.Height);
        while (sourceDensity >= 2.6 * resolution)
        {
            texels = HalfTexture(texels, sampleWidth, sampleHeight);
            sampleWidth = (sampleWidth + 1) / 2;
            sampleHeight = (sampleHeight + 1) / 2;
            texelScale *= .5;
            sourceDensity *= .5;
        }
        textureWidth = sampleWidth;
        textureHeight = sampleHeight;
        source = texels;

        width = (int)Math.Ceiling(stage.Width * resolution);
        height = (int)Math.Ceiling(stage.Height * resolution);
        stage.Width = width / resolution;
        stage.Height = height / resolution;
        this.stage = stage;
        pixels = new int[width * height];
        bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
        Drawing = new ImageDrawing(bitmap, stage);
        Vertices = (Point[])bindVertices.Clone();
        textureCoordinates = new Point[bindVertices.Length];
        var bounds = plate.Bounds;
        for (int i = 0; i < bindVertices.Length; i++)
        {
            Point bind = bindVertices[i];
            textureCoordinates[i] = new Point((bind.X - bounds.X) * originalWidth * texelScale / bounds.Width - .5,
                (bind.Y - bounds.Y) * originalHeight * texelScale / bounds.Height - .5);
        }
    }

    internal void Update()
    {
        var previous = coverage;
        for (int y = previous.Y; y < previous.Y + previous.Height; y++)
            Array.Clear(pixels, y * width + previous.X, previous.Width);
        coverage = Int32Rect.Empty;
        for (int row = 0; row < Vertices.Length - rowLength; row += rowLength)
        for (int column = 0; column < rowLength - 1; column++)
        {
            int a = row + column, b = a + 1, c = a + rowLength, d = c + 1;
            Rasterize(a, b, c);
            Rasterize(b, d, c);
        }

        // Upload the old region too, clearing any pixels vacated by this pose.
        pendingUpload = Union(pendingUpload, Union(previous, coverage));
        UpdatedPixels = Int32Rect.Empty;
        if (pendingUpload.IsEmpty || !bitmap.TryLock(new Duration(TimeSpan.Zero))) return;
        try
        {
            bitmap.WritePixels(pendingUpload, pixels, width * 4, pendingUpload.X, pendingUpload.Y);
            UpdatedPixels = pendingUpload;
            pendingUpload = Int32Rect.Empty;
        }
        finally
        {
            bitmap.Unlock();
        }
    }

    // Keep about 1.5 raster samples per physical display pixel, rounded up to avoid frequent reallocations.
    internal static double DisplayResolution(double pixelsPerArtworkUnit, double maximum) =>
        Math.Clamp(Math.Ceiling(pixelsPerArtworkUnit * 12.0) / 8.0, .25, maximum);

    private static int[] HalfTexture(int[] texels, int width, int height)
    {
        int halfWidth = (width + 1) / 2;
        var result = new int[halfWidth * ((height + 1) / 2)];
        for (int y = 0; y < height; y += 2)
        {
            int top = y * width;
            int bottom = Math.Min(y + 1, height - 1) * width;
            for (int x = 0; x < width; x += 2)
            {
                int right = Math.Min(x + 1, width - 1);
                uint a = (uint)texels[top + x];
                uint b = (uint)texels[top + right];
                uint c = (uint)texels[bottom + x];
                uint d = (uint)texels[bottom + right];
                uint rb = ((a & ColorLanes) + (b & ColorLanes) + (c & ColorLanes) + (d & ColorLanes) + 0x020002u) >> 2;
                uint ga = (((a >> 8) & ColorLanes) + ((b >> 8) & ColorLanes) + ((c >> 8) & ColorLanes) + ((d >> 8) & ColorLanes) + 0x020002u) >> 2;
                result[y / 2 * halfWidth + x / 2] = (int)((rb & ColorLanes) | ((ga & ColorLanes) << 8));
            }
        }
        return result;
    }

    internal bool Hit(Point point)
    {
        if (!stage.Contains(point)) return false;
        int x = (int)((point.X - stage.X) * resolution);
        int y = (int)((point.Y - stage.Y) * resolution);
        return x < width && y < height && (uint)pixels[y * width + x] >> 24 >= 100;
    }

    internal Rect VisibleBounds()
    {
        int left = width, right = 0, top = height, bottom = 0;
        for (int y = coverage.Y; y < coverage.Y + coverage.Height; y++)
        for (int x = coverage.X; x < coverage.X + coverage.Width; x++)
        {
            if ((uint)pixels[y * width + x] >> 24 == 0) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x + 1);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y + 1);
        }
        return top < bottom ? new Rect(stage.Left + left / resolution, stage.Top + top / resolution,
            (right - left) / resolution, (bottom - top) / resolution) : Rect.Empty;
    }

    private void Rasterize(int ia, int ib, int ic)
    {
        Point a = Pixel(Vertices[ia]), b = Pixel(Vertices[ib]), c = Pixel(Vertices[ic]);
        Vector ab = b - a, ac = c - a;
        double area = Cross(ab, ac);
        if (Math.Abs(area) < 1e-6) return;
        int left = Math.Max(0, (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) - .5));
        int right = Math.Min(width - 1, (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) - .5));
        int top = Math.Max(0, (int)Math.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - .5));
        int bottom = Math.Min(height - 1, (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) - .5));
        if (left > right || top > bottom) return;
        coverage = Union(coverage, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
        Point tex = textureCoordinates[ia];
        Vector tb = textureCoordinates[ib] - tex, tc = textureCoordinates[ic] - tex;
        double du = ac.Y / area, dv = -ab.Y / area;
        int dtx = (int)Math.Round((du * tb.X + dv * tc.X) * 65536.0);
        int dty = (int)Math.Round((du * tb.Y + dv * tc.Y) * 65536.0);
        double duv = du + dv;
        int texW = textureWidth, texW1 = texW - 1, texH1 = textureHeight - 1;
        int[] src = source, dstPixels = pixels;
        for (int y = top; y <= bottom; y++)
        {
            Vector offset = new Point(left + .5, y + .5) - a;
            double u0 = Cross(offset, ac) / area, v0 = Cross(ab, offset) / area;
            double lo = 0, hi = right - left;
            if (!ClipEdge(u0 + 1e-7, du, ref lo, ref hi) ||
                !ClipEdge(v0 + 1e-7, dv, ref lo, ref hi) ||
                !ClipEdge(1.0000001 - u0 - v0, -duv, ref lo, ref hi))
                continue;
            int start = (int)Math.Ceiling(lo);
            int end = (int)Math.Floor(hi);
            if (start > end) continue;
            double u = u0 + start * du, v = v0 + start * dv;
            int tx = (int)Math.Floor((tex.X + u * tb.X + v * tc.X) * 65536.0);
            int ty = (int)Math.Floor((tex.Y + u * tb.Y + v * tc.Y) * 65536.0);
            int index = y * width + left + start;
            for (int x = start; x <= end; x++, index++, tx += dtx, ty += dty)
            {
                int sx = tx >> 16, sy = ty >> 16;
                uint h = (uint)((tx >> 8) & 255), vf = (uint)((ty >> 8) & 255);
                uint color;
                if ((uint)sx < (uint)texW1 && (uint)sy < (uint)texH1)
                {
                    int ti = sy * texW + sx;
                    color = Interpolate(Interpolate((uint)src[ti], (uint)src[ti + 1], h),
                        Interpolate((uint)src[ti + texW], (uint)src[ti + texW + 1], h), vf);
                }
                else
                {
                    color = Interpolate(Interpolate(Read(sx, sy), Read(sx + 1, sy), h),
                        Interpolate(Read(sx, sy + 1), Read(sx + 1, sy + 1), h), vf);
                }
                uint alpha = color >> 24;
                if (alpha != 0)
                {
                    uint dst = (uint)dstPixels[index];
                    dstPixels[index] = (int)(alpha == 255 || dst == 0 ? color : BlendOver(color, dst, 256u - alpha));
                }
            }
        }
    }

    private static bool ClipEdge(double value, double slope, ref double lo, ref double hi)
    {
        if (Math.Abs(slope) < 1e-12) return value >= 0;
        double root = -value / slope;
        if (slope > 0) lo = Math.Max(lo, root);
        else hi = Math.Min(hi, root);
        return lo <= hi;
    }

    private uint Read(int x, int y) => (uint)x < textureWidth && (uint)y < textureHeight ? (uint)source[y * textureWidth + x] : 0;

    private static uint BlendOver(uint src, uint dst, uint invAlpha)
    {
        uint rb = (src & ColorLanes) + ((((dst & ColorLanes) * invAlpha) >> 8) & ColorLanes);
        uint ga = ((src >> 8) & ColorLanes) + (((((dst >> 8) & ColorLanes) * invAlpha) >> 8) & ColorLanes);
        return rb | (ga << 8);
    }

    private static uint Interpolate(uint a, uint b, uint t)
    {
        uint remaining = 256 - t;
        uint low = (((a & ColorLanes) * remaining + (b & ColorLanes) * t) >> 8) & ColorLanes;
        uint high = ((((a >> 8) & ColorLanes) * remaining + ((b >> 8) & ColorLanes) * t) >> 8) & ColorLanes;
        return low | (high << 8);
    }

    private static Int32Rect Union(Int32Rect a, Int32Rect b)
    {
        if (a.IsEmpty) return b;
        if (b.IsEmpty) return a;
        int left = Math.Min(a.X, b.X), top = Math.Min(a.Y, b.Y);
        return new Int32Rect(left, top, Math.Max(a.X + a.Width, b.X + b.Width) - left,
            Math.Max(a.Y + a.Height, b.Y + b.Height) - top);
    }

    private Point Pixel(Point point) => new((point.X - stage.X) * resolution, (point.Y - stage.Y) * resolution);
    private static double Cross(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;
}
