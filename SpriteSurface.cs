using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

// Rasterize a skinned sprite into one premultiplied surface. The neighboring cells share
// vertices and sample the same texture, without compositing overlapping clipped sprites.
internal class SpriteSurface
{
    private const int Columns = 4;
    private readonly int samplesPerSpan;
    private readonly double resolution;
    private const uint ColorLanes = 0x00ff00ff;
    private readonly SpriteMesh.Section[] bind;
    private readonly SpriteMesh.Section[] smooth;
    private readonly Point[] posed, textureCoordinates;
    private readonly Int32Rect pixelBounds;
    private readonly Rect stage;
    private readonly WriteableBitmap bitmap;
    private readonly int[] source, pixels;
    private readonly int textureWidth, textureHeight;
    private readonly int anchorA, anchorB, anchorC;
    private readonly double anchorU, anchorV;

    internal ImageDrawing Drawing { get; }
    protected Point TrackedPosition => posed[anchorA] + anchorU * (posed[anchorB] - posed[anchorA]) + anchorV * (posed[anchorC] - posed[anchorA]);

    internal SpriteSurface(RigArtwork.Plate plate, SpriteMesh.Section[] bindRows, Rect stage, double resolution,
        int samplesPerSpan = 1, Point? tracking = null)
    {
        bind = bindRows;
        this.resolution = resolution;
        this.samplesPerSpan = samplesPerSpan;
        smooth = new SpriteMesh.Section[(bind.Length - 1) * samplesPerSpan + 1];
        posed = new Point[smooth.Length * (Columns + 1)];
        textureCoordinates = new Point[posed.Length];
        var sprite = new FormatConvertedBitmap(plate.Image, PixelFormats.Pbgra32, null, 0);
        textureWidth = sprite.PixelWidth;
        textureHeight = sprite.PixelHeight;
        source = new int[textureWidth * textureHeight];
        sprite.CopyPixels(source, textureWidth * 4, 0);

        Rect bounds = plate.Bounds;
        int width = (int)Math.Ceiling(stage.Width * resolution);
        int height = (int)Math.Ceiling(stage.Height * resolution);
        stage.Width = width / resolution;
        stage.Height = height / resolution;
        this.stage = stage;
        pixelBounds = new Int32Rect(0, 0, width, height);
        pixels = new int[width * height];
        bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
        Drawing = new ImageDrawing(bitmap, stage);

        for (int row = 0; row < smooth.Length; row++)
        {
            int span = Math.Min(row / samplesPerSpan, bind.Length - 2);
            double t = (row - span * samplesPerSpan) / (double)samplesPerSpan;
            var section = Blend(bind[span], bind[span + 1], t);
            for (int column = 0; column <= Columns; column++)
            {
                int index = row * (Columns + 1) + column;
                Point point = Between(section.First, section.Second, column / (double)Columns);
                posed[index] = point;
                textureCoordinates[index] = new Point((point.X - bounds.X) * textureWidth / bounds.Width - .5,
                    (point.Y - bounds.Y) * textureHeight / bounds.Height - .5);
            }
        }

        if (tracking is not Point anchor) return;
        for (int row = 0; row < smooth.Length - 1; row++)
        for (int column = 0; column < Columns; column++)
        {
            int a = row * (Columns + 1) + column, b = a + 1, c = a + Columns + 1, d = c + 1;
            if (Contains(anchor, posed[a], posed[b], posed[c], out anchorU, out anchorV))
            {
                (anchorA, anchorB, anchorC) = (a, b, c);
                return;
            }
            if (Contains(anchor, posed[b], posed[d], posed[c], out anchorU, out anchorV))
            {
                (anchorA, anchorB, anchorC) = (b, d, c);
                return;
            }
        }
        throw new ArgumentException("The tracked point must be inside its bind mesh.", nameof(tracking));
    }

    internal void Update(SpriteMesh.Section[] control)
    {
        for (int span = 0; span < bind.Length - 1; span++)
        {
            int first = span * samplesPerSpan;
            smooth[first] = control[span];
            smooth[first + samplesPerSpan] = control[span + 1];
            bool safe = true;
            for (int step = 1; step <= samplesPerSpan; step++)
            {
                double t = step / (double)samplesPerSpan;
                if (step < samplesPerSpan)
                {
                    var source = Blend(bind[span], bind[span + 1], t);
                    smooth[first + step] = new(source.First + Displacement(span, t, true),
                        source.Second + Displacement(span, t, false));
                }
                safe &= Ordered(smooth[first + step - 1], smooth[first + step]);
            }
            if (!safe)
                for (int step = 1; step < samplesPerSpan; step++)
                    smooth[first + step] = Blend(control[span], control[span + 1], step / (double)samplesPerSpan);
        }

        Array.Clear(pixels);
        for (int row = 0; row < smooth.Length; row++)
        for (int column = 0; column <= Columns; column++)
            posed[row * (Columns + 1) + column] = Between(smooth[row].First, smooth[row].Second, column / (double)Columns);

        for (int row = 0; row < smooth.Length - 1; row++)
        for (int column = 0; column < Columns; column++)
        {
            int a = row * (Columns + 1) + column, b = a + 1, c = a + Columns + 1, d = c + 1;
            Rasterize(a, b, c);
            Rasterize(b, d, c);
        }
        bitmap.WritePixels(pixelBounds, pixels, pixelBounds.Width * 4, 0);

        Vector Displacement(int span, double t, bool first)
        {
            Vector a = Delta(span), b = Delta(span + 1);
            Vector va = (b - Delta(Math.Max(0, span - 1))) * .5;
            Vector vb = (Delta(Math.Min(bind.Length - 1, span + 2)) - a) * .5;
            double t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * va +
                (-2 * t3 + 3 * t2) * b + (t3 - t2) * vb;

            Vector Delta(int row) => first ? control[row].First - bind[row].First : control[row].Second - bind[row].Second;
        }
    }

    internal bool Hit(Point point)
    {
        if (!stage.Contains(point)) return false;
        int x = (int)((point.X - stage.X) * resolution);
        int y = (int)((point.Y - stage.Y) * resolution);
        return x < pixelBounds.Width && y < pixelBounds.Height && (uint)pixels[y * pixelBounds.Width + x] >> 24 >= 100;
    }

    internal Rect VisibleBounds()
    {
        int left = pixelBounds.Width, right = 0, top = pixelBounds.Height, bottom = 0;
        for (int y = 0; y < pixelBounds.Height; y++)
        for (int x = 0; x < pixelBounds.Width; x++)
        {
            if ((uint)pixels[y * pixelBounds.Width + x] >> 24 == 0) continue;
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
        Point a = Pixel(posed[ia]), b = Pixel(posed[ib]), c = Pixel(posed[ic]);
        Vector ab = b - a, ac = c - a;
        double area = Cross(ab, ac);
        if (Math.Abs(area) < 1e-6) return;
        int left = Math.Max(0, (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) - .5));
        int right = Math.Min(pixelBounds.Width - 1, (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) - .5));
        int top = Math.Max(0, (int)Math.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - .5));
        int bottom = Math.Min(pixelBounds.Height - 1, (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) - .5));
        Point tex = textureCoordinates[ia];
        Vector tb = textureCoordinates[ib] - tex, tc = textureCoordinates[ic] - tex;
        double du = ac.Y / area, dv = -ab.Y / area;
        for (int y = top; y <= bottom; y++)
        {
            Vector offset = new Point(left + .5, y + .5) - a;
            double u = Cross(offset, ac) / area, v = Cross(ab, offset) / area;
            int index = y * pixelBounds.Width + left;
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

    private Point Pixel(Point point) => new((point.X - stage.X) * resolution, (point.Y - stage.Y) * resolution);
    private static Point Between(Point a, Point b, double t) => a + (b - a) * t;
    private static SpriteMesh.Section Blend(SpriteMesh.Section a, SpriteMesh.Section b, double t) =>
        new(Between(a.First, b.First, t), Between(a.Second, b.Second, t));
    private static double Cross(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;
    private static bool Ordered(SpriteMesh.Section a, SpriteMesh.Section b) =>
        Cross(a.Second - a.First, b.First - a.First) < 0 && Cross(a.Second - a.First, b.Second - a.First) < 0 &&
        Cross(b.Second - b.First, a.First - b.First) > 0 && Cross(b.Second - b.First, a.Second - b.First) > 0;

    private static bool Contains(Point p, Point a, Point b, Point c, out double u, out double v)
    {
        double area = Cross(b - a, c - a);
        u = Cross(p - a, c - a) / area;
        v = Cross(b - a, p - a) / area;
        return u >= -1e-7 && v >= -1e-7 && u + v <= 1.0000001;
    }
}
