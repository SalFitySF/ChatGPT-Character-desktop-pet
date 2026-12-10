using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

// Interpolate the articulated rows, then render the shared vertices into one sprite.
internal class SpriteSurface
{
    private const int Columns = 4;
    private readonly int samplesPerSpan;
    private readonly SpriteMesh.Section[] bind;
    private readonly SpriteMesh.Section[] smooth;
    private readonly RigArtwork.Plate plate;
    private readonly Point[] bindVertices;
    private readonly Rect stage;
    private SpriteRasterizer rasterizer;
    private double resolution;
    private Point[] Posed => rasterizer.Vertices;
    private readonly int anchorA, anchorB, anchorC;
    private readonly double anchorU, anchorV;

    internal ImageDrawing Drawing => rasterizer.Drawing;
    protected Point TrackedPosition => Posed[anchorA] + anchorU * (Posed[anchorB] - Posed[anchorA]) + anchorV * (Posed[anchorC] - Posed[anchorA]);

    internal SpriteSurface(RigArtwork.Plate plate, SpriteMesh.Section[] bindRows, Rect stage, double resolution,
        int samplesPerSpan = 1, Point? tracking = null)
    {
        this.plate = plate;
        this.stage = stage;
        this.resolution = resolution;
        bind = bindRows;
        this.samplesPerSpan = samplesPerSpan;
        smooth = new SpriteMesh.Section[(bind.Length - 1) * samplesPerSpan + 1];
        bindVertices = new Point[smooth.Length * (Columns + 1)];

        for (int row = 0; row < smooth.Length; row++)
        {
            int span = Math.Min(row / samplesPerSpan, bind.Length - 2);
            double t = (row - span * samplesPerSpan) / (double)samplesPerSpan;
            var section = Blend(bind[span], bind[span + 1], t);
            for (int column = 0; column <= Columns; column++)
            {
                int index = row * (Columns + 1) + column;
                bindVertices[index] = Between(section.First, section.Second, column / (double)Columns);
            }
        }

        rasterizer = new SpriteRasterizer(plate, bindVertices, Columns + 1, stage, resolution);
        if (tracking is not Point anchor) return;
        for (int row = 0; row < smooth.Length - 1; row++)
        for (int column = 0; column < Columns; column++)
        {
            int a = row * (Columns + 1) + column, b = a + 1, c = a + Columns + 1, d = c + 1;
            if (Contains(anchor, Posed[a], Posed[b], Posed[c], out anchorU, out anchorV))
            {
                (anchorA, anchorB, anchorC) = (a, b, c);
                return;
            }
            if (Contains(anchor, Posed[b], Posed[d], Posed[c], out anchorU, out anchorV))
            {
                (anchorA, anchorB, anchorC) = (b, d, c);
                return;
            }
        }
        throw new ArgumentException("The tracked point must be inside its bind mesh.", nameof(tracking));
    }

    protected void SetResolution(double target)
    {
        if (resolution == target) return;
        var replacement = new SpriteRasterizer(plate, bindVertices, Columns + 1, stage, target);
        Posed.CopyTo(replacement.Vertices, 0);
        replacement.Update();
        rasterizer = replacement;
        resolution = target;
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

        for (int row = 0; row < smooth.Length; row++)
        for (int column = 0; column <= Columns; column++)
            Posed[row * (Columns + 1) + column] = Between(smooth[row].First, smooth[row].Second, column / (double)Columns);

        rasterizer.Update();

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

    internal bool Hit(Point point) => rasterizer.Hit(point);

    internal Rect VisibleBounds() => rasterizer.VisibleBounds();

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
