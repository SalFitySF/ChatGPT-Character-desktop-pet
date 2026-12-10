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
        textureWidth = sprite.PixelWidth;
        textureHeight = sprite.PixelHeight;
        source = new int[textureWidth * textureHeight];
        sprite.CopyPixels(source, textureWidth * 4, 0);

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
            textureCoordinates[i] = new Point((bind.X - bounds.X) * textureWidth / bounds.Width - .5,
                (bind.Y - bounds.Y) * textureHeight / bounds.Height - .5);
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
        for (int y = top; y <= bottom; y++)
        {
            Vector offset = new Point(left + .5, y + .5) - a;
            double u = Cross(offset, ac) / area, v = Cross(ab, offset) / area;
            int index = y * width + left;
            for (int x = left; x <= right; x++, index++, u += du, v += dv)
            {
                if (u < -1e-7 || v < -1e-7 || u + v > 1.0000001) continue;
                uint color = Sample(tex.X + u * tb.X + v * tc.X, tex.Y + u * tb.Y + v * tc.Y);
                if (color >> 24 != 0) pixels[index] = (int)color;
            }
        }
    }

    private uint Sample(double x, double y)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        uint h = (uint)((x - left) * 256), v = (uint)((y - top) * 256);
        if ((uint)left < (uint)(textureWidth - 1) && (uint)top < (uint)(textureHeight - 1))
        {
            int index = top * textureWidth + left;
            return Interpolate(Interpolate((uint)source[index], (uint)source[index + 1], h),
                Interpolate((uint)source[index + textureWidth], (uint)source[index + textureWidth + 1], h), v);
        }
        return Interpolate(Interpolate(Read(left, top), Read(left + 1, top), h),
            Interpolate(Read(left, top + 1), Read(left + 1, top + 1), h), v);
    }

    private uint Read(int x, int y) => (uint)x < textureWidth && (uint)y < textureHeight ? (uint)source[y * textureWidth + x] : 0;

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
