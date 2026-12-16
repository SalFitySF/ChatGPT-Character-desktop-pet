using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class EyeArtwork
{
    // The fixed aperture follows the silhouette of eye-white.png in bind coordinates.
    private static readonly Geometry Aperture = Geometry.Parse(
        "M 377,500 C 397,488 416,475 443,474 C 464,472 484,484 487,502 " +
        "C 489,521 479,541 464,551 C 454,558 432,557 421,552 C 396,543 386,519 377,500 Z");
    private readonly TranslateTransform leftIrisOffset = new(), rightIrisOffset = new();
    private readonly TranslateTransform leftPupilOffset = new(), rightPupilOffset = new();
    private readonly MatrixTransform mirror;
    private readonly MatrixTransform leftTurn = new(), rightTurn = new();
    private readonly double spriteWidth;
    private readonly DrawingGroup normalLeft, normalRight;
    private readonly RotateTransform leftSpiralTurn, rightSpiralTurn;

    internal DrawingGroup Open { get; } = new();
    internal DrawingGroup Glow { get; } = new() { Opacity = 0 };
    internal DrawingGroup Dizzy { get; } = new() { Opacity = 0 };
    internal DrawingGroup Happy { get; } = new() { Opacity = 0 };
    internal DrawingGroup Squeezed { get; } = new() { Opacity = 0 };
    internal BlinkArtwork Blink { get; }

    internal EyeArtwork(double spriteWidth)
    {
        this.spriteWidth = spriteWidth;
        mirror = new MatrixTransform(-1, 0, 0, 1, spriteWidth, 0);
        var whites = RigArtwork.Get("eye-white");
        var lash = RigArtwork.Get("eyelash");
        var iris = RigArtwork.Get("iris-normal-base");
        var pupil = RigArtwork.Get("pupil-normal");
        var litIris = RigArtwork.Get("iris-cold-base");
        var slit = RigArtwork.Get("pupil-cold");
        var reflection = new EllipseGeometry(new Point(457, 488.2), 9.45, 9.4);
        var litReflection = new EllipseGeometry(new Point(454.55, 484.4), 7.77, 8.3);
        normalLeft = BuildIris(iris, pupil, leftIrisOffset, leftPupilOffset, reflection);
        normalRight = BuildIris(iris, pupil, rightIrisOffset, rightPupilOffset, reflection);
        Blink = new BlinkArtwork(whites, Aperture, normalLeft, normalRight, mirror, leftTurn, rightTurn);
        var spiral = RigArtwork.Get("eye-dizzy");
        Point center = spiral.Bounds.Location + new Vector(spiral.Bounds.Width / 2, spiral.Bounds.Height / 2);
        leftSpiralTurn = new RotateTransform(0, center.X, center.Y);
        rightSpiralTurn = new RotateTransform(0, center.X, center.Y);
        Dizzy.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { spiral.Draw(leftSpiralTurn) } });
        Dizzy.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { new DrawingGroup { Transform = mirror, Children = { spiral.Draw(rightSpiralTurn) } } } });
        var happy = RigArtwork.Get("eye-happy");
        Happy.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { happy.Draw() } });
        Happy.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { new DrawingGroup { Transform = mirror, Children = { happy.Draw() } } } });
        var squeezed = RigArtwork.Get("eye-squeezed");
        Squeezed.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { squeezed.Draw() } });
        Squeezed.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { new DrawingGroup { Transform = mirror, Children = { squeezed.Draw() } } } });
        Open.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { BuildEye(normalLeft, null) } });
        Open.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { BuildEye(normalRight, mirror) } });
        Glow.Children.Add(new DrawingGroup { Transform = leftTurn, Children = { ThroughAperture(BuildIris(litIris, slit, leftIrisOffset, leftPupilOffset, litReflection)) } });
        Glow.Children.Add(new DrawingGroup { Transform = rightTurn, Children = { new DrawingGroup { Transform = mirror,
            Children = { ThroughAperture(BuildIris(litIris, slit, rightIrisOffset, rightPupilOffset, litReflection)) } } } });

        DrawingGroup BuildEye(DrawingGroup irisLayer, Transform? transform)
        {
            var eye = new DrawingGroup { Children = { whites.Draw(), ThroughAperture(irisLayer), lash.Draw() } };
            if (transform is not null) eye.Transform = transform;
            return eye;
        }
    }

    internal void SetHeadTurn(HeadTurnPose turn)
    {
        leftTurn.Matrix = turn.EyeMatrix(false, spriteWidth);
        rightTurn.Matrix = turn.EyeMatrix(true, spriteWidth);
    }

    private static DrawingGroup ThroughAperture(Drawing drawing) => new() { ClipGeometry = Aperture, Children = { drawing } };

    private static DrawingGroup BuildIris(RigArtwork.Plate iris, RigArtwork.Plate pupil,
        Transform irisOffset, Transform pupilOffset, Geometry reflection) => new()
    {
        Transform = irisOffset,
        Children = { iris.Draw(), pupil.Draw(pupilOffset), new DrawingGroup { ClipGeometry = reflection,
            Children = { new ImageDrawing(iris.Image, iris.Bounds) } } }
    };

    internal void SetExpression(double attack, double dizzy, double dizzyAngle, double happy = 0)
    {
        double nonHappy = 1 - happy;
        normalLeft.Opacity = normalRight.Opacity = (1 - attack) * nonHappy;
        Glow.Opacity = attack * nonHappy;
        Dizzy.Opacity = dizzy * nonHappy;
        Happy.Opacity = happy;
        if (dizzy > 0 && nonHappy > 0)
        {
            leftSpiralTurn.Angle = dizzyAngle;
            rightSpiralTurn.Angle = dizzyAngle + 38;
        }
    }

    internal void Look(Vector gaze)
    {
        double radius = new Vector(gaze.X / 13.5, gaze.Y / 10.5).Length;
        if (radius > 1) gaze /= radius;
        Vector iris = .4 * gaze;
        Vector pupil = gaze - iris;
        (leftIrisOffset.X, leftIrisOffset.Y) = (iris.X, iris.Y);
        (rightIrisOffset.X, rightIrisOffset.Y) = (-iris.X, iris.Y);
        (leftPupilOffset.X, leftPupilOffset.Y) = (pupil.X, pupil.Y);
        (rightPupilOffset.X, rightPupilOffset.Y) = (-pupil.X, pupil.Y);
    }
}
