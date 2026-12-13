using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

// Articulated viewer-right arm + 2-layer wide silk sleeve with real-time 2D Verlet cloth physics.
// Layer order: BackSleeve (draping ruffles behind arm) -> Arm (shoulder/inner sleeve/hand) -> FrontSleeve (upper canopy over arm).
internal sealed class ArticulatedArm
{
    private const int ArmCols = 5, ArmRows = 10;
    private const int FrontCols = 6, FrontRows = 7;
    private const int ClothCols = 6, ClothRows = 11;

    private readonly RigArtwork.Plate armPlate, frontPlate, backPlate;
    private readonly Point[] armRest, frontRest, backRest;
    private readonly Rect armStage, frontStage, backStage;

    // Verlet cloth state for the cascading 3-tier wide sleeve back drape
    private readonly Point[] clothPos, clothPrev;
    private readonly double[] restVLen, restHLen, restDiagR, restDiagL;
    private bool clothInitialized;

    private SpriteRasterizer armRaster, frontRaster, backRaster;
    private double resolution = 0.42;

    internal DrawingGroup BackSleeveDrawing { get; } = new();
    internal DrawingGroup ArmDrawing { get; } = new();
    internal DrawingGroup FrontSleeveDrawing { get; } = new();

    internal ArticulatedArm()
    {
        armPlate = RigArtwork.Get("arm-right");
        frontPlate = RigArtwork.Get("sleeve-right-front");
        backPlate = RigArtwork.Get("sleeve-right-back");

        armRest = BuildGrid(armPlate.Bounds, ArmCols, ArmRows);
        frontRest = BuildGrid(frontPlate.Bounds, FrontCols, FrontRows);
        backRest = BuildGrid(backPlate.Bounds, ClothCols, ClothRows);

        // Generous stages so arm lifting up beside the head and swinging ruffles never clip!
        armStage = Inflated(armPlate.Bounds, 180, 260, 210, 80);
        frontStage = Inflated(frontPlate.Bounds, 160, 220, 200, 120);
        backStage = Inflated(backPlate.Bounds, 180, 260, 220, 140);

        armRaster = new SpriteRasterizer(armPlate, armRest, ArmCols, armStage, resolution);
        frontRaster = new SpriteRasterizer(frontPlate, frontRest, FrontCols, frontStage, resolution);
        backRaster = new SpriteRasterizer(backPlate, backRest, ClothCols, backStage, resolution);

        armRaster.Update();
        frontRaster.Update();
        backRaster.Update();

        BackSleeveDrawing.Children.Add(backRaster.Drawing);
        ArmDrawing.Children.Add(armRaster.Drawing);
        FrontSleeveDrawing.Children.Add(frontRaster.Drawing);

        int n = backRest.Length;
        clothPos = new Point[n];
        clothPrev = new Point[n];
        restVLen = new double[n];
        restHLen = new double[n];
        restDiagR = new double[n];
        restDiagL = new double[n];
        PrecomputeClothConstraints();
    }

    internal void SetDisplayScale(double pixelsPerSourceUnit)
    {
        double requested = Math.Min(1.25, pixelsPerSourceUnit * 1.25);
        double previousLimit = requested <= .55 ? .55 : Math.Ceiling(requested * 8) / 8;
        double next = SpriteRasterizer.DisplayResolution(pixelsPerSourceUnit, previousLimit);
        if (next == resolution) return;

        armRaster = Resize(armPlate, armRest, ArmCols, armStage, armRaster, next);
        frontRaster = Resize(frontPlate, frontRest, FrontCols, frontStage, frontRaster, next);
        backRaster = Resize(backPlate, backRest, ClothCols, backStage, backRaster, next);
        resolution = next;

        BackSleeveDrawing.Children[0] = backRaster.Drawing;
        ArmDrawing.Children[0] = armRaster.Drawing;
        FrontSleeveDrawing.Children[0] = frontRaster.Drawing;
    }

    internal void Update(CharacterRig rig, double time, double delta, double wind, double armLift)
    {
        // 1. Update articulated arm mesh (smooth shoulder socket blend -> upper arm -> elbow -> forearm/hand)
        var armVerts = armRaster.Vertices;
        for (int i = 0; i < armRest.Length; i++)
            armVerts[i] = SkinArmPoint(rig, armRest[i]);
        armRaster.Update();

        // 2. Update upper white front sleeve canopy (pinned to upper arm at armband, drapes naturally over forearm with gravity sag)
        var frontVerts = frontRaster.Vertices;
        double frontLift = Math.Clamp(armLift, 0, 1);
        for (int r = 0; r < FrontRows; r++)
        {
            double v = (double)r / (FrontRows - 1); // 0 = armband top, 1 = curved cuff lip
            double sag = v * v;
            for (int c = 0; c < FrontCols; c++)
            {
                int idx = r * FrontCols + c;
                Point rest = frontRest[idx];
                double u = (double)c / (FrontCols - 1); // 0 = inner (torso side), 1 = outer (arm top side)
                // Inner bottom corner hangs softly toward torso/skirt; outer top follows the arm cleanly
                Point posedArm = SkinArmPoint(rig, rest);
                Point posedTorso = rig.Torso.World.Transform(rest);
                double armWeight = Math.Clamp(0.45 + 0.55 * u + (1 - v) * 0.45, 0, 1);
                Point p = Lerp(posedTorso, posedArm, armWeight);
                // When arm lifts upward, gravity softly pulls the loose lower wide cuff downward
                double gravityDrop = 58.0 * frontLift * sag * (1.0 - 0.35 * u);
                double breeze = (wind * 18.0 + 3.2 * Math.Sin(time * 2.3 - v * 1.4)) * sag;
                frontVerts[idx] = new Point(p.X + breeze, p.Y + gravityDrop);
            }
        }
        frontRaster.Update();

        // 3. Update 2D Verlet cloth simulation for the cascading 3-tier back wide sleeve!
        UpdateClothSleeve(rig, time, delta, wind, frontLift);
    }

    internal bool Hit(Point point) =>
        armRaster.Hit(point) || frontRaster.Hit(point) || backRaster.Hit(point);

    internal bool HitHand(Point point)
    {
        // Check if click hit the forearm/hand area (to trigger a friendly wave!)
        if (!armRaster.Hit(point)) return false;
        Point local = InverseTransform(armRaster.Vertices, armRest, point);
        return local.Y >= 850;
    }

    private Point SkinArmPoint(CharacterRig rig, Point point)
    {
        Point torso = rig.Torso.World.Transform(point);
        Point upper = rig.RightArm.World.Transform(point);
        Point fore = rig.RightForearm.World.Transform(point);
        // Smooth shoulder-to-torso socket blend so halter seam never tears
        double shoulderW = Smooth((point.Y - 680) / 72);
        Point arm = Lerp(torso, upper, shoulderW);
        // Smooth elbow bend across y = 835..905
        double elbowW = Smooth((point.Y - 835) / 72);
        return Lerp(arm, fore, elbowW);
    }

    private void UpdateClothSleeve(CharacterRig rig, double time, double delta, double wind, double armLift)
    {
        double dt = Math.Clamp(delta, 1.0 / 240.0, 1.0 / 30.0);
        double dt2 = dt * dt;

        // Compute top pinned anchors (Row 0 = horizontal span along the underside of the lifted arm/cuff,
        // ALWAYS ordered left-to-right so the hanging silk cascades straight DOWN under gravity instead of flipping sideways!)
        Point innerRest = backRest[0];
        Point outerRest = backRest[ClothCols - 1];
        Point innerPose = Lerp(rig.Torso.World.Transform(innerRest), SkinArmPoint(rig, new Point(628, 860)), 0.55 * armLift);
        Point cuffCenter = SkinArmPoint(rig, new Point(692, 922));
        // As arm lifts, outer cuff anchor follows the lifted forearm/wrist while keeping horizontal drape span
        Point outerPose = Lerp(SkinArmPoint(rig, outerRest), new Point(cuffCenter.X + 68, cuffCenter.Y + 18), armLift);
        innerPose.Y += 12.0 * armLift;

        Span<Point> topAnchors = stackalloc Point[ClothCols];
        for (int c = 0; c < ClothCols; c++)
        {
            double u = (double)c / (ClothCols - 1);
            Point restPosed = Lerp(rig.Torso.World.Transform(backRest[c]), SkinArmPoint(rig, backRest[c]), 0.35 + 0.65 * u);
            Point liftedLine = Lerp(innerPose, outerPose, u);
            // Smooth arch along the cuff top when lifted
            liftedLine.Y -= 14.0 * armLift * Math.Sin(Math.PI * u);
            topAnchors[c] = Lerp(restPosed, liftedLine, armLift);
        }

        if (!clothInitialized)
        {
            clothInitialized = true;
            for (int r = 0; r < ClothRows; r++)
            for (int c = 0; c < ClothCols; c++)
            {
                int i = r * ClothCols + c;
                Point init = r == 0 ? topAnchors[c] : rig.Torso.World.Transform(backRest[i]);
                clothPos[i] = clothPrev[i] = init;
            }
        }

        // Pin row 0
        for (int c = 0; c < ClothCols; c++)
            clothPos[c] = clothPrev[c] = topAnchors[c];

        // Real gravity-driven Verlet cloth: strong downward gravity pulls all 3 cascading ruffle tiers straight down
        // from the raised forearm, swaying gently with inertia as the hand waves!
        double damping = Math.Exp(-7.2 * dt);
        double gravity = 5600.0;
        double windAccel = wind * 1550.0 + rig.SleeveWindOffset * 26.0;
        double restStiffness = (1.0 - 0.92 * armLift) * 18.0; // Exact original silhouette at rest, pure flowing gravity when arm lifts!

        for (int r = 1; r < ClothRows; r++)
        {
            double v = (double)r / (ClothRows - 1);
            double flutter = Math.Sin(time * 3.0 - v * 2.4) * (85.0 + 190.0 * armLift);
            for (int c = 0; c < ClothCols; c++)
            {
                int i = r * ClothCols + c;
                Point cur = clothPos[i];
                Point prev = clothPrev[i];
                Vector vel = (cur - prev) * damping;
                if (vel.LengthSquared > 900) vel *= 30.0 / vel.Length;

                // Vertical gravity-hanging reference offset (columns gently gather slightly inward as they drape down)
                double colDx = (backRest[i].X - backRest[c].X) * (1.0 - 0.14 * armLift * v);
                double colDy = backRest[i].Y - backRest[c].Y;
                Point gravityRef = new(topAnchors[c].X + colDx, topAnchors[c].Y + colDy);

                double ax = windAccel * (0.25 + 0.75 * v) + flutter * v + (gravityRef.X - cur.X) * (restStiffness + 4.5 * armLift);
                double ay = gravity + (gravityRef.Y - cur.Y) * restStiffness;

                clothPrev[i] = cur;
                clothPos[i] = new Point(cur.X + vel.X + ax * dt2, cur.Y + vel.Y + ay * dt2);
            }
        }

        // Iterative inextensible cloth constraints (ZERO stiff shear constraints so silk shears freely into vertical gravity folds!)
        for (int iter = 0; iter < 8; iter++)
        {
            for (int c = 0; c < ClothCols; c++) clothPos[c] = topAnchors[c];

            // Vertical structural constraints (keeps exact silk length hanging downward)
            for (int r = 0; r < ClothRows - 1; r++)
            for (int c = 0; c < ClothCols; c++)
            {
                int a = r * ClothCols + c, b = (r + 1) * ClothCols + c;
                SolveDistance(a, b, restVLen[a], pinA: r == 0, stiffness: 0.98);
            }

            // Horizontal spacing constraints (keeps ruffle width clean & prevents column bunching/inversion)
            double widthFactor = 1.0 - 0.16 * armLift;
            for (int r = 1; r < ClothRows; r++)
            for (int c = 0; c < ClothCols - 1; c++)
            {
                int a = r * ClothCols + c, b = a + 1;
                double targetW = restHLen[a] * widthFactor;
                SolveDistance(a, b, targetW, pinA: false, stiffness: 0.78);
                // Prevent left-right column foldover
                if (clothPos[b].X < clothPos[a].X + targetW * 0.45)
                {
                    double mid = (clothPos[a].X + clothPos[b].X) * 0.5;
                    double half = targetW * 0.25;
                    clothPos[a] = new Point(mid - half, clothPos[a].Y);
                    clothPos[b] = new Point(mid + half, clothPos[b].Y);
                }
            }

            // Soft inner skirt clearance so hanging ruffle drapes naturally beside the right skirt
            for (int r = 1; r < ClothRows; r++)
            {
                double v = (double)r / (ClothRows - 1);
                double minX = 610 + 78 * v;
                for (int c = 0; c < ClothCols; c++)
                {
                    int i = r * ClothCols + c;
                    if (clothPos[i].X < minX)
                        clothPos[i] = new Point(clothPos[i].X + (minX - clothPos[i].X) * 0.45, clothPos[i].Y);
                }
            }
        }

        var verts = backRaster.Vertices;
        for (int i = 0; i < clothPos.Length; i++) verts[i] = clothPos[i];
        backRaster.Update();
    }

    private void SolveDistance(int a, int b, double targetLen, bool pinA, double stiffness)
    {
        Vector d = clothPos[b] - clothPos[a];
        double len = d.Length;
        if (len < 1e-5) return;
        double diff = (len - targetLen) / len * stiffness;
        Vector corr = d * diff;
        if (pinA)
        {
            clothPos[b] -= corr;
        }
        else
        {
            clothPos[a] += corr * 0.42;
            clothPos[b] -= corr * 0.58;
        }
    }

    private void PrecomputeClothConstraints()
    {
        for (int r = 0; r < ClothRows; r++)
        for (int c = 0; c < ClothCols; c++)
        {
            int i = r * ClothCols + c;
            if (r < ClothRows - 1) restVLen[i] = (backRest[i + ClothCols] - backRest[i]).Length;
            if (c < ClothCols - 1) restHLen[i] = (backRest[i + 1] - backRest[i]).Length;
            if (r < ClothRows - 1 && c < ClothCols - 1) restDiagR[i] = (backRest[i + ClothCols + 1] - backRest[i]).Length;
            if (r < ClothRows - 1 && c > 0) restDiagL[i] = (backRest[i + ClothCols - 1] - backRest[i]).Length;
        }
    }

    private static Point[] BuildGrid(Rect bounds, int cols, int rows)
    {
        var pts = new Point[cols * rows];
        for (int r = 0; r < rows; r++)
        {
            double y = bounds.Top + bounds.Height * r / (rows - 1);
            for (int c = 0; c < cols; c++)
                pts[r * cols + c] = new Point(bounds.Left + bounds.Width * c / (cols - 1), y);
        }
        return pts;
    }

    private static Rect Inflated(Rect r, double left, double top, double right, double bottom) =>
        new(r.Left - left, r.Top - top, r.Width + left + right, r.Height + top + bottom);

    private static SpriteRasterizer Resize(RigArtwork.Plate plate, Point[] rest, int cols, Rect stage, SpriteRasterizer old, double next)
    {
        var resized = new SpriteRasterizer(plate, rest, cols, stage, next);
        old.Vertices.CopyTo(resized.Vertices, 0);
        resized.Update();
        return resized;
    }

    private static Point InverseTransform(Point[] posed, Point[] rest, Point query)
    {
        // Approximate rest-space coordinate by nearest mesh vertex for fast hit-region checks
        int best = 0;
        double bestD = double.MaxValue;
        for (int i = 0; i < posed.Length; i++)
        {
            double d = (posed[i] - query).LengthSquared;
            if (d < bestD) { bestD = d; best = i; }
        }
        return rest[best];
    }

    private static Point Lerp(Point a, Point b, double t) => a + (b - a) * t;
    private static double Smooth(double v) { double x = Math.Clamp(v, 0, 1); return x * x * (3 - 2 * x); }
}
