using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

// All joint positions are in the same bind coordinates as the original front sprite.
internal sealed class Bone(Point anchor, Bone? parent = null)
{
    internal Point Anchor { get; } = anchor;
    internal MatrixTransform Local { get; } = new();
    internal MatrixTransform World { get; } = new();

    internal void Pose(double degrees, double drop = 0, double slide = 0)
    {
        Matrix local = Matrix.Identity;
        local.RotateAt(degrees, Anchor.X, Anchor.Y);
        local.Translate(slide, drop);
        Local.Matrix = local;
        if (parent is not null) local.Append(parent.World.Matrix);
        World.Matrix = local;
    }
}

internal sealed class CharacterRig
{
    internal Bone Pelvis { get; } = new(new Point(525, 870));
    internal Bone Torso { get; }
    internal Bone Head { get; }
    internal Bone LeftHorn { get; }
    internal Bone RightHorn { get; }
    internal Bone TailRoot { get; }
    internal Bone RightArm => rightArm;
    internal Bone RightForearm => rightForearm;
    internal double SleeveWindOffset => sleeve.Offset;

    private readonly Bone leftArm, rightArm, leftForearm, rightForearm;
    private readonly Bone leftThigh, rightThigh, leftShin, rightShin, leftFoot, rightFoot;
    private readonly Bone hem;
    private double clothAngle, clothVelocity;
    private FabricSpring sleeve, skirt, train;

    private struct FabricSpring
    {
        internal double Offset;
        private double velocity;

        internal void Follow(double target, double delta, double stiffness, double damping)
        {
            Offset -= target;
            DampedSpring.Advance(ref Offset, ref velocity, delta, stiffness, damping);
            Offset += target;
        }
    }

    internal CharacterRig()
    {
        Torso = new(new Point(525, 813), Pelvis);
        Head = new(new Point(525, 623), Torso);
        LeftHorn = new(new Point(316, 345), Head);
        RightHorn = new(new Point(DragonArt.SpriteWidth - LeftHorn.Anchor.X, LeftHorn.Anchor.Y), Head);
        TailRoot = new(new Point(813, 1241), Pelvis);
        leftArm = new(new Point(434, 708), Torso);
        rightArm = new(new Point(616, 708), Torso);
        leftForearm = new(new Point(383, 874), leftArm);
        rightForearm = new(new Point(667, 874), rightArm);
        leftThigh = new(new Point(468, 879), Pelvis);
        rightThigh = new(new Point(577, 879), Pelvis);
        leftShin = new(new Point(455, 1130), leftThigh);
        rightShin = new(new Point(594, 1130), rightThigh);
        leftFoot = new(new Point(449, 1420), leftShin);
        rightFoot = new(new Point(575, 1420), rightShin);
        hem = new(new Point(525, 825), Pelvis);
    }

    internal void Pose(double time, double delta, double hop, double headTap, double wings, double wind,
        double look = 0, double headShake = 0, double flinch = 0, IdlePose idle = default,
        double rightArmLift = 0, double rightForearmWave = 0)
    {
        double rhythm = Math.Sin(time * 2.1);
        double recovery = Math.Sin(time * 2.1 - .45);
        Pelvis.Pose(.16 * rhythm + .62 * hop);
        // Tuck the chin and yield through the waist, keeping the hem and feet planted.
        double nod = idle.Nod;
        Torso.Pose(-.18 * recovery - 1.65 * hop + .6 * nod - 2.2 * rightArmLift, 28 * flinch + 9 * nod);
        Head.Pose(.25 * rhythm + 1.7 * headTap + .80 * hop + 1.45 * look + headShake + idle.Tilt,
            17 * flinch + 27 * nod);
        LeftHorn.Pose(-.25 * wings);
        RightHorn.Pose(.25 * wings);
        TailRoot.Pose(0);
        leftArm.Pose(.42 * rhythm - 4.2 * hop);
        rightArm.Pose(-.40 * recovery + 4.0 * hop - 48.0 * rightArmLift);
        leftForearm.Pose(.42 * recovery - 3.3 * hop);
        rightForearm.Pose(-.46 * rhythm + 3.1 * hop - 68.0 * rightArmLift + rightForearmWave);
        leftThigh.Pose(-.95 * hop);
        rightThigh.Pose(1.04 * hop);
        leftShin.Pose(1.75 * hop);
        rightShin.Pose(-1.84 * hop);
        leftFoot.Pose(-.6 * hop, -3 * hop);
        rightFoot.Pose(.7 * hop, -2 * hop);

        // The waist is pinned. The long skirt responds more slowly than the bones and settles with damping.
        double target = .6 * rhythm - 2.0 * hop + 1.6 * wind;
        delta = Math.Clamp(delta, 0, .045);
        clothVelocity = (clothVelocity + (target - clothAngle) * 72 * delta) * Math.Exp(-9 * delta);
        clothAngle = Math.Clamp(clothAngle + clothVelocity * delta, -3.3, 3.3);
        hem.Pose(clothAngle);

        // A traveling load down the free edges. The shoulder, hands, waist and shoes stay anchored.
        sleeve.Follow(23 * idle.Wind, delta, 14, 6.4);
        skirt.Follow(.86 * sleeve.Offset, delta, 11, 5.7);
        train.Follow(1.14 * skirt.Offset, delta, 9.4, 5.3);
    }

    internal Point Skin(Point point)
    {
        Point upper = Torso.World.Transform(point);
        double lower = Fade((point.Y - 818) / 245);
        if (lower > 0)
        {
            Point cloth = hem.World.Transform(point);
            double farRight = Fade((point.X - 479) / 90);
            double lowerLeg = Fade((point.Y - 1060) / 167);
            double shoe = Fade((point.Y - 1390) / 50);
            Point left = Between(leftThigh.World.Transform(point), leftShin.World.Transform(point), lowerLeg);
            Point right = Between(rightThigh.World.Transform(point), rightShin.World.Transform(point), lowerLeg);
            left = Between(left, leftFoot.World.Transform(point), shoe);
            right = Between(right, rightFoot.World.Transform(point), shoe);
            double underLeg = Fade((194 - Math.Abs(point.X - 525)) / 120);
            double legWeight = (.22 + .7 * shoe) * underLeg;
            upper = Between(upper, Between(cloth, Between(left, right, farRight), legWeight), lower);
        }
        // Only skin the viewer-left arm inside BodySkin; the viewer-right arm & wide sleeve use independent ArticulatedArm + Verlet cloth.
        double armHeight = Fade((point.Y - 697) / 96) * (1 - Fade((point.Y - 1000) / 92));
        double arm = point.X < 525 ? Fade((525 - point.X - 69) / 103) * armHeight : 0;
        if (arm > 0)
        {
            Point shoulder = leftArm.World.Transform(point);
            Point wrist = leftForearm.World.Transform(point);
            upper = Between(upper, Between(shoulder, wrist, Fade((point.Y - 814) / 123)), arm);
        }
        if (sleeve.Offset != 0 || skirt.Offset != 0 || train.Offset != 0)
        {
            double outside = Fade((Math.Abs(point.X - 525) - 112) / 175);
            double freeSleeve = Fade((point.Y - 738) / 178) * (1 - Fade((point.Y - 915) / 177));
            double freeSkirt = Fade((point.Y - 928) / 275);
            double cloth = skirt.Offset + (train.Offset - skirt.Offset) * Fade((point.Y - 1160) / 250);
            double tip = sleeve.Offset * freeSleeve * outside * outside;
            double wrist = Fade((Math.Abs(point.X - 525) - 205) / 55);
            double pinned = Fade((point.Y - 925) / 39) * (1 - Fade((point.Y - 1035) / 57));
            double shift = (tip + cloth * freeSkirt * outside) * (1 - pinned * (1 - wrist));
            upper.Offset(shift, -(.16 + .32 * freeSleeve) * Math.Abs(shift));
        }
        return upper;
    }

    private static double Fade(double value)
    {
        double x = Math.Clamp(value, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static Point Between(Point a, Point b, double t) => a + (b - a) * t;
}

// Neighboring columns use the same posed vertices, including across the sleeves and skirt.
internal sealed class BodySkin
{
    private readonly RigArtwork.Plate plate;
    private readonly Point[] rest;
    private readonly int rowLength;
    private readonly Rect stage;
    private SpriteRasterizer rasterizer;
    private double resolution = .375;
    internal DrawingGroup Drawing { get; } = new();

    internal BodySkin(RigArtwork.Plate plate)
    {
        this.plate = plate;
        Rect bounds = plate.Bounds;
        double[] xs = [bounds.Left, 257, 298, 342, 424, 525, 595, 627, 657, 685, 719, 751, 790, bounds.Right];
        double[] ys = [bounds.Top, 693, 739, 792, 843, 887, 925, 964, 1000, 1035, 1092, 1160,
            1240, 1340, 1417, bounds.Bottom];
        rowLength = xs.Length;
        rest = new Point[xs.Length * ys.Length];
        for (int y = 0; y < ys.Length; y++)
        for (int x = 0; x < xs.Length; x++)
            rest[y * rowLength + x] = new Point(xs[x], ys[y]);
        bounds.Inflate(72, 42);
        stage = bounds;
        rasterizer = new SpriteRasterizer(plate, rest, rowLength, stage, resolution);
        rasterizer.Update();
        Drawing.Children.Add(rasterizer.Drawing);
    }

    internal void SetDisplayScale(double pixelsPerSourceUnit)
    {
        // Keep extra samples at larger sizes without reallocating the texture for every slider step.
        double requested = Math.Min(1.25, pixelsPerSourceUnit * 1.25);
        double previousLimit = requested <= .55 ? .55 : Math.Ceiling(requested * 8) / 8;
        double next = SpriteRasterizer.DisplayResolution(pixelsPerSourceUnit, previousLimit);
        if (next == resolution) return;
        var resized = new SpriteRasterizer(plate, rest, rowLength, stage, next);
        rasterizer.Vertices.CopyTo(resized.Vertices, 0);
        resized.Update();
        rasterizer = resized;
        resolution = next;
        Drawing.Children[0] = rasterizer.Drawing;
    }

    internal void Update(CharacterRig rig)
    {
        var vertices = rasterizer.Vertices;
        for (int i = 0; i < rest.Length; i++) vertices[i] = rig.Skin(rest[i]);
        rasterizer.Update();
    }

    internal bool Hit(Point point) => rasterizer.Hit(point);
}
