using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

// Adjacent triangles share posed vertices, so fabric bends without separate strips sliding apart.
internal sealed class SpriteMesh
{
    internal readonly record struct Section(Point First, Point Second);

    private readonly Section[] posed;
    private readonly double[] shadows;
    private readonly List<Triangle> pieces = new();
    private readonly Func<Point, bool>? partHit;
    public DrawingGroup Drawing { get; } = new();

    public SpriteMesh(BitmapSource image, BitmapSource? shaded, Rect sprite, Geometry mask, Section[] sections,
        double seamOverlap = 1.2, Func<Point, bool>? partHit = null)
    {
        this.partHit = partHit;
        posed = (Section[])sections.Clone();
        shadows = new double[sections.Length - 1];
        for (int index = 0; index < sections.Length - 1; index++)
        {
            Add(index, false, sections[index].First, sections[index].Second, sections[index + 1].First);
            Add(index, true, sections[index].Second, sections[index + 1].Second, sections[index + 1].First);
        }

        void Add(int index, bool lower, Point a, Point b, Point c)
        {
            var polygon = new StreamGeometry();
            using (var dc = polygon.Open())
            {
                dc.BeginFigure(a, true, true);
                dc.LineTo(b, true, false);
                dc.LineTo(c, true, false);
            }
            // A subpixel overlap hides the anti-aliased seams without altering the outside contour.
            var overlap = new CombinedGeometry(GeometryCombineMode.Union, polygon,
                polygon.GetWidenedPathGeometry(new Pen(Brushes.Black, seamOverlap)));
            var clip = new CombinedGeometry(GeometryCombineMode.Intersect, mask, overlap).GetFlattenedPathGeometry();
            if (clip.Bounds.IsEmpty) return;
            clip.Freeze();
            var piece = new Triangle(index, lower, a, b, c, clip, image, shaded, sprite);
            Drawing.Children.Add(piece.Layer);
            pieces.Add(piece);
        }
    }

    public void SetSection(int index, Point first, Point second) => posed[index] = new(first, second);

    public void SetShadow(int strip, double amount) => shadows[strip] = amount;

    public void Update()
    {
        foreach (Triangle piece in pieces)
            piece.Update(posed[piece.Index], posed[piece.Index + 1], shadows[piece.Index]);
    }

    public bool Hit(Point point, SpriteArtwork artwork)
    {
        foreach (Triangle piece in pieces)
        {
            if (!piece.Bounds.Contains(point)) continue;
            var source = piece.Backward.Transform(point);
            if (source.X >= 0 && source.Y >= 0 && (partHit?.Invoke(source) ?? artwork.IsOpaque((int)source.X, (int)source.Y)) &&
                piece.Clip.FillContains(source)) return true;
        }
        return false;
    }

    private sealed class Triangle
    {
        private readonly bool lower;
        private readonly Matrix originalInverse;
        private readonly MatrixTransform transform = new();
        private readonly DrawingGroup? shade;
        public int Index { get; }
        public Geometry Clip { get; }
        public Rect Bounds { get; private set; }
        public Matrix Backward { get; private set; }
        public DrawingGroup Layer { get; }

        public Triangle(int index, bool lower, Point a, Point b, Point c, Geometry clip,
            BitmapSource image, BitmapSource? shaded, Rect sprite)
        {
            Index = index;
            this.lower = lower;
            Clip = clip;
            var inverse = Basis(a, b, c);
            inverse.Invert();
            originalInverse = inverse;
            Bounds = clip.Bounds;
            Backward = Matrix.Identity;
            Layer = new DrawingGroup { Transform = transform, ClipGeometry = clip, Children = { new ImageDrawing(image, sprite) } };
            if (shaded is not null)
            {
                shade = new DrawingGroup { Opacity = 0, Children = { new ImageDrawing(shaded, sprite) } };
                Layer.Children.Add(shade);
            }
        }

        public void Update(Section first, Section second, double shadow)
        {
            Matrix target = lower ? Basis(first.Second, second.Second, second.First)
                : Basis(first.First, first.Second, second.First);
            var matrix = originalInverse;
            matrix.Append(target);
            if (!matrix.HasInverse) return;
            transform.Matrix = matrix;
            Bounds = Rect.Transform(Clip.Bounds, matrix);
            matrix.Invert();
            Backward = matrix;
            if (shade is not null) shade.Opacity = shadow;
        }

        private static Matrix Basis(Point a, Point b, Point c) =>
            new(b.X - a.X, b.Y - a.Y, c.X - a.X, c.Y - a.Y, a.X, a.Y);
    }
}
