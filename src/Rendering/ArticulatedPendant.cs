using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class ArticulatedPendant
{
    private const double CordMassFraction = .055;
    private const double QuickClickInterval = .34;
    private static readonly RigArtwork.Plate Clasp = RigArtwork.Get("ornament");
    private static readonly RigArtwork.Plate Cord = RigArtwork.Get("tassel");
    private static readonly Point ClaspPivot = new(750, 416);
    internal static readonly Point ClaspCenter = Clasp.Bounds.Location + (Vector)Clasp.Bounds.Size / 2;
    // There are three joints: between the first and second bead, between the second and third,
    // and at the base of the third bead where the fibers start. The first bead is part of the clasp's pose.
    private static readonly Point[] Joints = [new(744, 506), new(744, 532), new(744, 550)];
    private static readonly double[] JointBlendWidths = [4, 3, 3];
    private static readonly double[] Frequencies = [19, 17, 14];
    private static readonly double[] Damping = [6.8, 7.2, 6];
    private static readonly double[] Limits = [18, 11, 11];
    private readonly MatrixTransform claspPose = new();
    private readonly SpriteMesh.Section[] bind = new SpriteMesh.Section[2 + Joints.Length * 2];
    private readonly SpriteMesh.Section[] posed;
    private readonly Matrix[] segments = new Matrix[Joints.Length + 1];
    private readonly double[] angle = new double[Joints.Length], velocity = new double[Joints.Length];
    private readonly SpriteSurface surface;
    private readonly DrawingGroup artwork;
    private double claspAngle, claspVelocity;
    private double lastClick = double.NegativeInfinity;
    private int quickClicks;
    private bool swinging;

    internal DrawingGroup Drawing { get; }

    internal ArticulatedPendant()
    {
        Rect bounds = Cord.Bounds;
        bind[0] = Section(bounds.Bottom);
        for (int i = 0; i < Joints.Length; i++)
        {
            int joint = Joints.Length - 1 - i;
            double jointY = Joints[joint].Y;
            bind[2 * i + 1] = Section(jointY + JointBlendWidths[joint]);
            bind[2 * i + 2] = Section(jointY - JointBlendWidths[joint]);
        }
        bind[^1] = Section(bounds.Top);
        posed = (SpriteMesh.Section[])bind.Clone();
        bounds.Inflate(100, 24);
        surface = new SpriteSurface(Cord, bind, bounds, 1);
        artwork = new DrawingGroup { Children = { surface.Drawing, Clasp.Draw() } };
        Drawing = new DrawingGroup { Transform = claspPose, Children = { artwork } };
        ApplyPose();

        SpriteMesh.Section Section(double y) => new(new(Cord.Bounds.Left, y), new(Cord.Bounds.Right, y));
    }

    internal void Swing(double now)
    {
        quickClicks = now - lastClick <= QuickClickInterval ? Math.Min(3, quickClicks + 1) : 0;
        lastClick = now;
        // Project the lower cord a little ahead so each quick click reinforces the ongoing swing.
        double tipDirection = claspAngle + angle[0] + angle[1] + angle[2] + .06 * (velocity[1] + velocity[2]);
        double direction = quickClicks > 0 && tipDirection < 0 ? -1 : 1;
        claspVelocity = direction * (135 + 25 * quickClicks);
        velocity[0] = direction * (344 + 64 * quickClicks);
        swinging = true;
    }

    internal void Advance(double delta, double breeze = 0)
    {
        if (!swinging && breeze == 0) return;
        // The heavy brooch barely turns. Air catches the longer, lighter tassel below it.
        double rest = -3.5 * breeze;
        claspAngle -= rest;
        DampedSpring.Advance(ref claspAngle, ref claspVelocity, delta, 24, 8.4);
        claspAngle += rest;
        swinging = claspAngle != 0 || claspVelocity != 0;
        for (int i = 0; i < Joints.Length; i++)
        {
            double target = i == 0 ? -.20 * claspAngle - 14 * breeze : .87 * angle[i - 1];
            angle[i] -= target;
            DampedSpring.Advance(ref angle[i], ref velocity[i], delta, Frequencies[i], Damping[i]);
            angle[i] = Math.Clamp(angle[i] + target, -Limits[i], Limits[i]);
            swinging |= angle[i] != 0 || velocity[i] != 0;
        }
        ApplyPose();
    }

    private void ApplyPose()
    {
        var clasp = Matrix.Identity;
        clasp.RotateAt(claspAngle, ClaspPivot.X, ClaspPivot.Y);
        claspPose.Matrix = clasp;
        segments[0] = Matrix.Identity;
        for (int i = 0; i < Joints.Length; i++)
        {
            var bone = Matrix.Identity;
            bone.RotateAt(angle[i], Joints[i].X, Joints[i].Y);
            bone.Append(segments[i]);
            segments[i + 1] = bone;
        }
        for (int row = 0; row < bind.Length; row++)
        {
            var bone = segments[Joints.Length - row / 2];
            posed[row] = new(bone.Transform(bind[row].First), bone.Transform(bind[row].Second));
        }
        surface.Update(posed);
    }

    internal bool Hit(Point point)
    {
        var inverse = claspPose.Matrix;
        inverse.Invert();
        Point local = inverse.Transform(point);
        return Clasp.Hit(local) || surface.Hit(local);
    }

    internal PendantLaunch Detach(Matrix headToArt)
    {
        // Capture the exact connected silhouette visible on the last attached frame.
        var snapshot = artwork.CloneCurrentValue();
        snapshot.Freeze();
        var placement = claspPose.Matrix;
        placement.Append(headToArt);
        var cordCenter = segments[^1].Transform(new Point(744, 563));
        var center = ClaspCenter + CordMassFraction * (cordCenter - ClaspCenter);
        Rect bounds = Clasp.Bounds;
        bounds.Union(surface.VisibleBounds());
        var launch = new PendantLaunch(snapshot, placement, bounds, center, Math.Clamp(.32 * claspVelocity + 64, 43, 87));
        claspAngle = claspVelocity = 0;
        Array.Clear(angle);
        Array.Clear(velocity);
        lastClick = double.NegativeInfinity;
        quickClicks = 0;
        swinging = false;
        ApplyPose();
        return launch;
    }
}
