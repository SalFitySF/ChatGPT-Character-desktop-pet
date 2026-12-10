using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class BlinkArtwork
{
    private static readonly string[] LashNames = ["blink-lash-lowering", "blink-lash-half", "blink-lash-narrow", "blink-lash-closed"];
    private readonly Pose[] poses = new Pose[LashNames.Length];

    private readonly record struct Pose(DrawingGroup Drawing, TranslateTransform Lid);

    internal DrawingGroup Drawing { get; } = new() { Opacity = 0 };

    internal BlinkArtwork(RigArtwork.Plate whites, Geometry aperture, DrawingGroup leftIris,
        DrawingGroup rightIris, Transform mirror)
    {
        for (int i = 0; i < poses.Length; i++)
        {
            var lash = RigArtwork.Get(LashNames[i]);
            var lid = new TranslateTransform();
            Geometry? belowLid = i == poses.Length - 1 ? null : TraceOpening(lash, aperture.Bounds, lid);
            var pair = new DrawingGroup { Opacity = 0,
                Children = { BuildEye(leftIris, null), BuildEye(rightIris, mirror) } };
            poses[i] = new Pose(pair, lid);
            Drawing.Children.Add(pair);

            DrawingGroup BuildEye(DrawingGroup iris, Transform? transform)
            {
                var eye = new DrawingGroup();
                if (transform is not null) eye.Transform = transform;
                if (belowLid is not null)
                {
                    eye.Children.Add(new DrawingGroup { ClipGeometry = aperture, Children = {
                        new DrawingGroup { ClipGeometry = belowLid, Children = { whites.Draw(), iris } } } });
                }
                eye.Children.Add(lash.Draw(lid));
                return eye;
            }
        }
    }

    private static Geometry TraceOpening(RigArtwork.Plate lash, Rect aperture, Transform lid)
    {
        // Keep the clip just inside the lower lash edge so the moving iris meets the ink without a white seam.
        var shape = new StreamGeometry { Transform = lid };
        var points = new List<Point>();
        double floor = aperture.Bottom + 17;
        for (double x = Math.Floor(aperture.Left) - 1; x <= Math.Ceiling(aperture.Right) + 2; x += 1.5)
        {
            double y = lash.Bounds.Bottom - .4;
            while (y >= lash.Bounds.Top && !lash.Hit(new Point(x, y))) y -= .65;
            points.Add(new Point(x, y >= lash.Bounds.Top ? y - 1.5 : floor));
        }
        using (var context = shape.Open())
        {
            context.BeginFigure(new Point(points[0].X, floor), true, true);
            context.PolyLineTo(points, true, false);
            context.LineTo(new Point(points[^1].X, floor), true, false);
        }
        return shape;
    }

    internal double Show(double closure, double visibility)
    {
        double position = closure * poses.Length;
        int lower = (int)position;
        double fraction = position - lower;
        double blend = fraction * fraction * (3 - 2 * fraction);
        Drawing.Opacity = closure > 0 ? visibility : 0;
        for (int i = 0; i < poses.Length; i++)
        {
            int frame = i + 1;
            double opacity = frame == lower ? 1 - blend : frame == lower + 1 ? blend : 0;
            var pose = poses[i];
            pose.Drawing.Opacity = opacity;
            if (opacity > 0)
                pose.Lid.Y = Math.Clamp((position - frame) * 16.25, -11, 11);
        }
        return lower == 0 ? visibility * (1 - blend) : 0;
    }
}
