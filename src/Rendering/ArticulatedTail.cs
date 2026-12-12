using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class ArticulatedTail
{
    private static readonly Point Tip = new(879, 920);
    private static readonly Point TuckPivot = new(813, 1241);
    private static readonly Point[] Bind = [new(783, 1322), new(824, 1288), new(860, 1241), new(893, 1195),
        new(925, 1144), new(950, 1093), new(946, 1045), new(930, 995), new(902, 952), new(878, 917)];
    // The midsection slopes down through the strike. Only the last segment turns back up.
    private static readonly double[] LashAngles = [0, 0, 0, 37, 73, 106, 121, 127, 110];
    // The skin turns more gradually than the joints through the wide part of the tail.
    // This keeps the inside of the bend from folding back over the neighboring row of scales.
    private static readonly double[] LashSkinAngles = [0, 0, 0, 0, 0, 0, 0, 11, 28, 41, 60, 78, 97, 115, 122, 124, 118, 112, 111];
    private static readonly double[] TuckAngles = [-70.5, -89.5, -89.5, -91.5, -95.5, -98.5, -100.5, -98.5, -89.5];
    private readonly Point[] centers = new Point[Bind.Length];
    private readonly double[] angles = new double[Bind.Length - 1];
    private readonly double[] fireAngles = new double[Bind.Length - 1];
    private readonly SpriteMesh.Section[] rows;
    private readonly SpriteMesh.Section[] posed;
    private readonly TailSurface surface;
    private readonly Transform root;

    internal DrawingGroup Drawing { get; }
    internal Point PosedTip => root.Transform(surface.Tip);
    internal Point Joint(int index) => centers[index];

    internal ArticulatedTail(RigArtwork.Plate plate, Transform root)
    {
        this.root = root;
        Rect bounds = plate.Bounds;
        rows = new SpriteMesh.Section[angles.Length * 2 + 1];
        posed = new SpriteMesh.Section[rows.Length];
        var heights = new double[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            heights[i] = i % 2 == 0 ? Bind[i / 2].Y : (Bind[i / 2].Y + Bind[i / 2 + 1].Y) / 2;
        }
        // Follow the silhouette, especially where the tip tapers. Wide transparent columns
        // would make the last triangles cover the far side of a sharp bend.
        for (int i = 0; i < rows.Length; i++)
        {
            double left = bounds.Right, right = bounds.Left;
            int top = (int)Math.Floor(heights[Math.Min(i + 1, heights.Length - 1)]);
            int bottom = (int)Math.Ceiling(heights[Math.Max(0, i - 1)]);
            for (int y = top; y <= bottom; y++)
            {
                for (double x = bounds.Left + .5; x < left; x++)
                {
                    if (!plate.Hit(new Point(x, y))) continue;
                    left = x;
                    break;
                }
                for (double x = bounds.Right - .5; x > right; x--)
                {
                    if (!plate.Hit(new Point(x, y))) continue;
                    right = x;
                    break;
                }
            }
            rows[i] = left < right
                ? new(new Point(Math.Max(bounds.Left, left - 5), heights[i]), new Point(Math.Min(bounds.Right, right + 5), heights[i]))
                : new(new Point(bounds.Left, heights[i]), new Point(bounds.Right, heights[i]));
        }
        surface = new TailSurface(plate, rows, Tip);
        Drawing = new DrawingGroup { Transform = root, Children = { surface.Drawing } };
    }

    internal void SetDisplayScale(double pixelsPerArtworkUnit)
    {
        surface.SetDisplayScale(pixelsPerArtworkUnit);
        if (Drawing.Children[0] != surface.Drawing) Drawing.Children[0] = surface.Drawing;
    }

    internal void Pose(double time, double tuck, double flame, double happy, double wagWeight = 1,
        double petting = 0)
    {
        double hold = Pulse(tuck, .12, .45, .93, 1.54);
        double tuckTurn = TuckTurn(tuck);
        centers[0] = TuckPivot + Rotate(Bind[0] - TuckPivot, tuckTurn);
        double wag = petting > 0 ? petting : Pulse(happy, .08, .32, 1.95, 2.39) * wagWeight;
        double wagPhase = petting > 0 ? time * 11.9 + .45 * Math.Sin(3 * time) : happy * 11.9;
        for (int i = 0; i < angles.Length; i++)
        {
            double along = i / (angles.Length - 1.0);
            // The lowest three segments form the visible base. Only tucking can turn them in toward the skirt.
            double distal = Math.Max(0, (i - 2) / (angles.Length - 3.0));
            double flexibility = distal * distal;
            double trail = flame - .018 * Math.Max(0, i - 3);
            double lash = Pulse(trail, .085, .375, ReactionTimeline.TailFlameOut, 1.72);
            double windup = Pulse(trail, 0, .075, .10, .22);
            double rebound = Pulse(trail, 1.42, 1.72, 1.83, 2.04);
            double sway = flexibility * (14 * Math.Sin(time * 4.5 - 2.8 * distal) +
                3 * Math.Sin(time * 7.2 - 5.2 * distal));
            double waggle = wag > 0 ? 32 * distal * (.45 + .55 * distal) * wag *
                Math.Sin(wagPhase - distal * 2.0) : 0;

            // The base turns into the skirt first. The bend travels outward and the tip follows.
            double turn = TuckTurn(tuck - .10 * along);
            double fold = Ease((tuck - .08 - .14 * along) / .275) *
                (1 - Ease((tuck - .93 - .12 * along) / .42));
            double tipCurl = -16 * flexibility * Pulse(tuck - .105 * along, .10, .26, .36, .52);
            double unfold = 13 * flexibility * Pulse(tuck - .08 * along, 1.25, 1.48, 1.54, 1.66);
            fireAngles[i] = LashAngles[i] * lash;
            angles[i] = turn + sway * (1 - Math.Max(hold, Math.Max(lash, wag))) + waggle + TuckAngles[i] * fold + tipCurl +
                unfold + fireAngles[i] - flexibility * (13 * windup + 11 * rebound);
            centers[i + 1] = centers[i] + Rotate(Bind[i + 1] - Bind[i], angles[i]);
        }

        double skinStrain = Pulse(flame, .10, .34, ReactionTimeline.TailFlameOut, 1.73);
        double stretchBudget = 57 * skinStrain;
        Vector stretch = default;
        SpriteMesh.Section previous = default;
        for (int i = 0; i < rows.Length; i++)
        {
            int joint = i / 2;
            bool halfway = i % 2 != 0;
            Point center = halfway ? centers[joint] + .5 * (centers[joint + 1] - centers[joint]) : centers[joint];
            Point bindCenter = halfway ? Bind[joint] + .5 * (Bind[joint + 1] - Bind[joint]) : Bind[joint];
            double angle = RowAngle(angles, joint, halfway);
            double fullBend = RowAngle(LashAngles, joint, halfway);
            if (fullBend > 0)
                angle += (LashSkinAngles[i] - fullBend) * RowAngle(fireAngles, joint, halfway) / fullBend;
            double depth = 1 - .32 * hold;
            Point left = center + Rotate(depth * (rows[i].First - bindCenter), angle) + stretch;
            Point right = center + Rotate(depth * (rows[i].Second - bindCenter), angle) + stretch;
            // The broad scales next to the dress dip at their exposed edge. The inner edge stays pinned.
            double dip = 31 * skinStrain * Pulse(bindCenter.Y, 1110, 1205, 1257, 1322);
            left.Y += dip * Ease((rows[i].First.X - 790) / 130);
            right.Y += dip * Ease((rows[i].Second.X - 790) / 130);
            if (i > 6 && stretchBudget > 0)
            {
                // Open compressed rows along the bend while the lower three segments stay in place.
                double gap = .32 * skinStrain * (rows[i - 1].First.Y - rows[i].First.Y);
                Vector adjustment = Relieve(previous, left, right, gap, stretchBudget);
                stretchBudget -= adjustment.Length;
                stretch += adjustment;
                left += adjustment;
                right += adjustment;
            }
            previous = posed[i] = new SpriteMesh.Section(left, right);
        }
        surface.Update(posed);
    }

    internal bool Hit(Point local) => surface.Hit(local);

    private static Vector Relieve(SpriteMesh.Section previous, Point left, Point right, double gap, double limit)
    {
        Vector lower = previous.Second - previous.First, upper = right - left;
        lower.Normalize();
        upper.Normalize();
        lower = new Vector(lower.Y, -lower.X);
        upper = new Vector(upper.Y, -upper.X);
        Vector forward = lower + upper;
        forward.Normalize();
        double lowerGap = Math.Min((left - previous.First) * lower, (right - previous.First) * lower);
        double upperGap = Math.Min((left - previous.First) * upper, (left - previous.Second) * upper);
        double required = Math.Max((gap - lowerGap) / (forward * lower), (gap - upperGap) / (forward * upper));
        return forward * Math.Clamp(required, 0, Math.Min(14, limit));
    }

    private static double RowAngle(double[] bones, int joint, bool halfway) => halfway || joint == 0 ? bones[joint]
        : joint == bones.Length ? bones[^1] : .5 * (bones[joint - 1] + bones[joint]);

    private static Vector Rotate(Vector vector, double degrees)
    {
        var angle = degrees * Math.PI / 180;
        var sine = Math.Sin(angle);
        var cosine = Math.Cos(angle);
        return new Vector(vector.X * cosine - vector.Y * sine, vector.X * sine + vector.Y * cosine);
    }

    private static double Pulse(double t, double start, double peak, double release, double end)
        => Ease((t - start) / (peak - start)) * Ease((end - t) / (end - release));

    private static double TuckTurn(double t) => -16 * Pulse(t, .025, .235, .90, 1.35);

    private static double Ease(double t)
    {
        double x = Math.Clamp(t, 0, 1);
        return x * x * (3 - 2 * x);
    }
}
