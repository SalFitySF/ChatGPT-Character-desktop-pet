using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class TailEffects
{
    private const double EmberStart = .85;
    private readonly DrawingGroup flame;
    private readonly MatrixTransform flamePose = new();
    private readonly (DrawingGroup Art, MatrixTransform Pose)[] embers = new (DrawingGroup, MatrixTransform)[12];
    private Point? emberOrigin;
    internal DrawingGroup Drawing { get; } = new() { Opacity = 0 };

    internal TailEffects()
    {
        flame = RigArtwork.Get("tail-flame").Draw(flamePose);
        Drawing.Children.Add(flame);
        var sprite = RigArtwork.Get("tail-ember");
        for (int i = 0; i < embers.Length; i++)
        {
            var pose = new MatrixTransform();
            DrawingGroup art = sprite.Draw(pose);
            embers[i] = (art, pose);
            Drawing.Children.Add(art);
        }
    }

    internal void Update(double elapsed, Point tip)
    {
        if (elapsed is < 0 or > 2.18)
        {
            Drawing.Opacity = 0;
            emberOrigin = null;
            return;
        }
        Drawing.Opacity = 1;
        double grow = Ease((elapsed - .17) / .17);
        double vanish = 1 - Ease((elapsed - .77) / (ReactionTimeline.TailFlameOut - .77));
        flame.Opacity = grow * vanish;
        Matrix shape = Matrix.Identity;
        shape.Scale(.34 + grow * (.64 + .08 * Math.Sin(elapsed * 23)), .42 + grow * (.55 + .09 * Math.Sin(elapsed * 31)));
        shape.Skew(3 * Math.Sin(elapsed * 13), 0);
        shape.Rotate(7 + 8 * Math.Sin(elapsed * 15));
        shape.Translate(tip.X + 1, tip.Y - 13);
        flamePose.Matrix = shape;

        if (elapsed >= EmberStart) emberOrigin ??= tip + new Vector(2, -69);
        for (int i = 0; i < embers.Length; i++)
        {
            var (art, pose) = embers[i];
            double age = elapsed - EmberStart - i * .026;
            double life = .72 + .09 * (i % 5);
            if (age < 0 || age >= life || emberOrigin is not Point start)
            {
                art.Opacity = 0;
                continue;
            }
            double fade = Ease(age / .07) * (1 - Ease((age / life - .34) / .66));
            double drift = i * 2.39996;
            double size = (.43 + i % 4 * .14) * (.65 + fade * .35);
            Matrix particle = Matrix.Identity;
            particle.Scale(size, size);
            particle.Rotate(16 * Math.Sin(drift + age * 2));
            particle.Translate(start.X + Math.Cos(drift) * 21 + (70 + 8 * (i % 7)) * age,
                start.Y + Math.Sin(drift) * 26 - (82 + 11 * (i % 5)) * age - 22 * age * age);
            pose.Matrix = particle;
            art.Opacity = fade * (.72 + .28 * Math.Sin(age * 14 + drift) * Math.Sin(age * 14 + drift));
        }
    }

    private static double Ease(double value)
    {
        double x = Math.Clamp(value, 0, 1);
        return x * x * (3 - 2 * x);
    }
}
