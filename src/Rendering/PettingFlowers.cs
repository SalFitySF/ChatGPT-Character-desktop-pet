using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class PettingFlowers
{
    private const double BloomInterval = .75, BloomLifetime = 1.88;
    private readonly DrawingGroup[] blooms = new DrawingGroup[4];
    private readonly MatrixTransform[] poses = new MatrixTransform[4];
    internal DrawingGroup Drawing { get; } = new() { Opacity = 0 };

    internal PettingFlowers()
    {
        // Share the petals and highlights across all four gently drifting blossoms.
        var flower = new DrawingGroup();
        using (var dc = flower.Open())
        {
            var outline = new Pen(new SolidColorBrush(Color.FromRgb(118, 63, 158)), 3.5);
            var petals = new SolidColorBrush(Color.FromRgb(207, 146, 255));
            var light = new SolidColorBrush(Color.FromRgb(246, 217, 255));
            var silhouette = new GeometryGroup { FillRule = FillRule.Nonzero };
            var highlights = new GeometryGroup();
            for (int i = 0; i < 5; i++)
            {
                var turn = new RotateTransform(72 * i);
                silhouette.Children.Add(new EllipseGeometry(new Point(0, -18), 13, 17, turn));
                highlights.Children.Add(new EllipseGeometry(new Point(-3, -27), 3.6, 2.4, turn));
            }
            dc.DrawGeometry(null, new Pen(outline.Brush, 6), silhouette);
            dc.DrawGeometry(petals, null, silhouette);
            dc.DrawGeometry(light, null, highlights);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 220, 122)), outline, default, 10, 10);
            dc.DrawEllipse(Brushes.White, null, new Point(-3, -3), 3, 3);
        }
        flower.Freeze();
        for (int i = 0; i < blooms.Length; i++)
        {
            poses[i] = new MatrixTransform();
            blooms[i] = new DrawingGroup { Transform = poses[i], Children = { flower } };
            Drawing.Children.Add(blooms[i]);
        }
    }

    internal void Update(double elapsed, double weight)
    {
        if (Drawing.Opacity != weight) Drawing.Opacity = weight;
        if (weight == 0) return;
        double cycle = BloomInterval * blooms.Length;
        for (int i = 0; i < blooms.Length; i++)
        {
            double age = (elapsed - BloomInterval * i) % cycle;
            if (age < 0 || age >= BloomLifetime)
            {
                blooms[i].Opacity = 0;
                continue;
            }
            double t = age / BloomLifetime;
            int side = i % 2 == 0 ? -1 : 1;
            double appear = IdlePose.Ease(t / .13);
            double fade = IdlePose.Ease((1 - t) / .32);
            double size = (i is 0 or 3 ? 1.22 : .83) *
                (.35 + .65 * appear + .15 * Math.Sin(Math.PI * Math.Min(1, t / .28))) * (.68 + .32 * fade);
            var pose = Matrix.Identity;
            pose.Scale(size, size);
            pose.Rotate(side * (82 * t - 26 + 12 * i));
            pose.Translate(DragonArt.SpriteWidth / 2.0 + side * (397 + 78 * t + 23 * Math.Sin(Math.Tau * t + i)),
                490 - 338 * t + 30 * Math.Sin(i * 2));
            poses[i].Matrix = pose;
            blooms[i].Opacity = appear * fade;
        }
    }
}
