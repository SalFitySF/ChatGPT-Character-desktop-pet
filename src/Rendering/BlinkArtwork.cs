using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class BlinkArtwork
{
    // Each column follows the underside of the ink, from the outer lashes to the inner corner.
    private const int Columns = 29;
    private readonly Pose[] poses;
    private readonly Point[] edge = new Point[Columns];
    private readonly PathFigure window = new() { IsClosed = true };
    private readonly PolyLineSegment outline = new();
    private readonly DrawingGroup visibleEye = new();
    private double previous = -1;

    private sealed class Pose
    {
        internal readonly Point[] Edge = new Point[Columns];
        private readonly SpriteMesh.Section[] bind = new SpriteMesh.Section[Columns];
        private readonly SpriteMesh.Section[] posed = new SpriteMesh.Section[Columns];
        private readonly SpriteSurface surface;
        internal DrawingGroup Lash { get; } = new() { Opacity = 0 };

        internal Pose(string name, double tipX, double sidePadding = 0)
        {
            var plate = RigArtwork.Get(name);
            Rect bounds = plate.Bounds;
            for (int i = 0; i < Columns; i++)
            {
                // The longest lash sweeps outward as the lid lowers. Keep that landmark
                // on the same mesh rib in every pose so it does not fork during a blend.
                const int tip = 8;
                double x = i <= tip ? tipX - (tipX - bounds.Left - sidePadding) * (tip - i) / tip :
                    tipX + (bounds.Right - sidePadding - tipX) * (i - tip) / (Columns - 1 - tip);
                bind[i] = new(new Point(x, bounds.Top), new Point(x, bounds.Bottom));
                // Extend the nearest stroke through the transparent sprite padding.
                double sample = Math.Clamp(x, 365, 489);
                double y = bounds.Bottom;
                while (y > bounds.Top && !plate.Hit(new Point(sample, y))) y -= .25;
                Edge[i] = new Point(x, y);
            }
            surface = new SpriteSurface(plate, bind, new Rect(345, 430, 165, 145), 1.5);
            Lash.Children.Add(surface.Drawing);
        }

        internal void Align(Point[] target, double opacity)
        {
            Lash.Opacity = opacity;
            if (opacity == 0) return;
            for (int i = 0; i < Columns; i++)
            {
                var delta = target[i] - Edge[i];
                posed[i] = new(bind[i].First + delta, bind[i].Second + delta);
            }
            surface.Update(posed);
        }
    }

    internal DrawingGroup Drawing { get; } = new() { Opacity = 0 };

    internal BlinkArtwork(RigArtwork.Plate whites, Geometry aperture, DrawingGroup leftIris,
        DrawingGroup rightIris, Transform mirror, Transform leftTurn, Transform rightTurn)
    {
        poses = [new("eyelash", 405, sidePadding: 7), new("blink-lash-lowering", 397),
            new("blink-lash-half", 392), new("blink-lash-narrow", 389), new("blink-lash-closed", 388)];
        window.Segments.Add(outline);
        for (int i = 0; i < Columns * 2; i++) outline.Points.Add(default);
        var opening = new PathGeometry { Figures = { window } };
        DrawingGroup Eye(DrawingGroup iris) => new()
        {
            ClipGeometry = aperture,
            Children = { new DrawingGroup { ClipGeometry = opening, Children = { whites.Draw(), iris } } }
        };
        visibleEye.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { Eye(leftIris) } });
        visibleEye.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { new DrawingGroup { Transform = mirror, Children = { Eye(rightIris) } } } });
        Drawing.Children.Add(visibleEye);
        var lashes = new DrawingGroup();
        foreach (var pose in poses) lashes.Children.Add(pose.Lash);
        Drawing.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { lashes } });
        Drawing.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { new DrawingGroup { Transform = mirror, Children = { lashes } } } });
    }

    internal double Show(double closure, double visibility)
    {
        if (closure <= 0)
        {
            Drawing.Opacity = 0;
            return visibility;
        }
        Drawing.Opacity = visibility;
        if (closure == previous) return 0;
        previous = closure;
        double position = closure * (poses.Length - 1);
        int lower = Math.Min((int)position, poses.Length - 2);
        double fraction = position - lower;
        var from = poses[lower];
        var to = poses[lower + 1];

        // Move one shared aperture continuously. The lower lid rises to meet the lash
        // at full closure, so there is never a second translucent iris underneath.
        double lift = Ease((closure - .64) / .36);
        visibleEye.Opacity = closure < 1 ? 1 : 0;
        for (int i = 0; i < Columns; i++)
        {
            Point anchor = edge[i] = from.Edge[i] + (to.Edge[i] - from.Edge[i]) * fraction;
            double x = anchor.X;
            double top = anchor.Y - 3;
            double lowerArc = 558 - .012 * (x - 438) * (x - 438);
            outline.Points[i] = new Point(x, top);
            outline.Points[Columns * 2 - 1 - i] = new Point(x, top + Math.Max(0, lowerArc - top) * (1 - lift));
        }
        window.StartPoint = outline.Points[0];
        // Register the two ink layers before blending. Keep one fully opaque throughout.
        double blend = Ease(fraction);
        foreach (var pose in poses)
            pose.Align(edge, pose == from ? Math.Min(1, 2 * (1 - blend)) : pose == to ? Math.Min(1, 2 * blend) : 0);
        return 0;
    }

    private static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
