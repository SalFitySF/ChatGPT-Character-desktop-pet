using System;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

// Live2D-style 2.5D head perspective parameters and face contour mesh.
internal readonly record struct HeadTurnPose(double Yaw, double Pitch)
{
    internal static readonly HeadTurnPose Neutral = new(0, 0);

    // 2.5D affine transform around an anchor for a facial feature sitting at approximate depth Z.
    internal Matrix FeatureMatrix(Point anchor, double depthX, double depthY, double foreshorten = 0.14)
    {
        double absYaw = Math.Abs(Yaw);
        double sx = 1 - foreshorten * absYaw;
        double sy = 1 - 0.05 * Math.Abs(Pitch);
        double dx = depthX * Yaw;
        double dy = -depthY * Pitch;
        var m = Matrix.Identity;
        m.ScaleAt(sx, sy, anchor.X, anchor.Y);
        m.Translate(dx, dy);
        return m;
    }

    // Independent left/right eye 2.5D transform: near eye stays fuller while far eye compresses into 3/4 view.
    internal Matrix EyeMatrix(bool rightEye, double spriteWidth)
    {
        double centerX = rightEye ? spriteWidth - 432 : 432;
        const double centerY = 510;
        double x0 = centerX - 525; // -93 for viewer-left, +93 for viewer-right
        double angle = Yaw * 0.40;
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        const double eyeDepth = 80;
        double dx = x0 * (cos - 1) + eyeDepth * sin;
        bool isFar = rightEye ? Yaw > 0 : Yaw < 0;
        double absYaw = Math.Abs(Yaw);
        double sx = isFar ? 1 - 0.22 * absYaw : 1 + 0.03 * absYaw;
        double sy = 1 - 0.06 * Math.Abs(Pitch);
        double dy = -21 * Pitch + (isFar ? -3.0 : 1.5) * absYaw;
        var m = Matrix.Identity;
        m.ScaleAt(sx, sy, centerX, centerY);
        m.Translate(dx, dy);
        return m;
    }

    internal Matrix HornMatrix(bool rightHorn)
    {
        double anchorX = rightHorn ? 733 : 316;
        const double anchorY = 345;
        bool isFar = rightHorn ? Yaw > 0 : Yaw < 0;
        double absYaw = Math.Abs(Yaw);
        double dx = isFar ? -15 * Yaw : 19 * Yaw;
        double dy = 10 * Pitch;
        double sx = isFar ? 1 - 0.20 * absYaw : 1 + 0.05 * absYaw;
        var m = Matrix.Identity;
        m.ScaleAt(sx, 1, anchorX, anchorY);
        m.Translate(dx, dy);
        return m;
    }

    internal Matrix EarMatrix(bool rightEar)
    {
        double anchorX = rightEar ? 742 : 308;
        const double anchorY = 538;
        bool isFar = rightEar ? Yaw > 0 : Yaw < 0;
        double absYaw = Math.Abs(Yaw);
        double dx = isFar ? -24 * Yaw : 14 * Yaw;
        double dy = 9 * Pitch;
        double sx = isFar ? 1 - 0.30 * absYaw : 1 + 0.06 * absYaw;
        var m = Matrix.Identity;
        m.ScaleAt(sx, 1, anchorX, anchorY);
        m.Translate(dx, dy);
        return m;
    }

    internal Matrix BackHairMatrix()
    {
        var m = Matrix.Identity;
        m.ScaleAt(1 + 0.025 * Math.Abs(Yaw), 1, 525, 520);
        m.Translate(-26 * Yaw, 13 * Pitch);
        return m;
    }

    internal Matrix PendantMatrix()
    {
        const double anchorX = 750, anchorY = 420;
        double sx = Yaw > 0 ? 1 - 0.18 * Yaw : 1 + 0.05 * (-Yaw);
        double dx = Yaw > 0 ? 8 * Yaw : 20 * Yaw;
        double dy = -12 * Pitch;
        var m = Matrix.Identity;
        m.ScaleAt(sx, 1, anchorX, anchorY);
        m.Translate(dx, dy);
        return m;
    }

    internal Matrix CowlickMatrix()
    {
        var m = Matrix.Identity;
        m.Translate(-7 * Yaw, 11 * Pitch);
        return m;
    }
}

// Deformable 9x9 mesh for head.png so the cheek & jawline sculpt naturally into a 3/4 anime silhouette.
internal sealed class HeadSkin
{
    private const int Cols = 9, Rows = 9;
    private readonly RigArtwork.Plate plate;
    private readonly Point[] rest;
    private readonly Rect stage;
    private SpriteRasterizer rasterizer;
    private double resolution = 0.75;
    private double lastYaw = double.NaN, lastPitch = double.NaN;
    internal DrawingGroup Drawing { get; } = new();

    internal HeadSkin(RigArtwork.Plate plate)
    {
        this.plate = plate;
        Rect bounds = plate.Bounds;
        rest = new Point[Cols * Rows];
        for (int r = 0; r < Rows; r++)
        {
            double v = (double)r / (Rows - 1);
            double y = bounds.Top + bounds.Height * v;
            for (int c = 0; c < Cols; c++)
            {
                double u = (double)c / (Cols - 1);
                double x = bounds.Left + bounds.Width * u;
                rest[r * Cols + c] = new Point(x, y);
            }
        }
        stage = bounds;
        stage.Inflate(38, 28);
        rasterizer = new SpriteRasterizer(plate, rest, Cols, stage, resolution);
        rasterizer.Update();
        Drawing.Children.Add(rasterizer.Drawing);
    }

    internal void SetDisplayScale(double pixelsPerSourceUnit)
    {
        double requested = Math.Min(1.25, pixelsPerSourceUnit * 1.25);
        double next = SpriteRasterizer.DisplayResolution(pixelsPerSourceUnit, Math.Max(0.65, Math.Ceiling(requested * 8) / 8));
        if (next == resolution) return;
        var resized = new SpriteRasterizer(plate, rest, Cols, stage, next);
        rasterizer.Vertices.CopyTo(resized.Vertices, 0);
        resized.Update();
        rasterizer = resized;
        resolution = next;
        Drawing.Children[0] = rasterizer.Drawing;
    }

    internal void Update(HeadTurnPose turn)
    {
        if (Math.Abs(turn.Yaw - lastYaw) < 1e-4 && Math.Abs(turn.Pitch - lastPitch) < 1e-4) return;
        lastYaw = turn.Yaw;
        lastPitch = turn.Pitch;

        Rect bounds = plate.Bounds;
        double cx = bounds.Left + bounds.Width * 0.5;
        double halfW = bounds.Width * 0.5;
        double yaw = turn.Yaw;
        double pitch = turn.Pitch;
        double absYaw = Math.Abs(yaw);
        var vertices = rasterizer.Vertices;

        for (int i = 0; i < rest.Length; i++)
        {
            Point p = rest[i];
            double nx = (p.X - cx) / halfW;                   // -1 (left) .. +1 (right)
            double ny = (p.Y - bounds.Top) / bounds.Height;   //  0 (top)  .. +1 (chin)
            double farSide = Math.Clamp(nx * Math.Sign(yaw), 0, 1);
            double nearSide = Math.Clamp(-nx * Math.Sign(yaw), 0, 1);

            // Classic anime 3/4 face contour sculpting:
            // - Slight temple indent near eye level (ny ~ 0.60)
            // - Cute rounded chibi cheek contour (ny ~ 0.78)
            // - Smooth chin shift toward turn direction (ny ~ 1.0)
            double cheekCurve = Math.Exp(-Math.Pow((ny - 0.78) / 0.16, 2));
            double templeIndent = Math.Exp(-Math.Pow((ny - 0.54) / 0.14, 2));
            double chinWeight = Smooth((ny - 0.70) / 0.30);

            double dx = 7.0 * yaw;
            // Far side gently compresses slightly while sculpting cheek/temple
            dx += Math.Sign(yaw) * farSide * absYaw * (-9.5 * templeIndent + 6.5 * cheekCurve - 5.0 * (1 - ny));
            // Near side stays full & rounds smoothly
            dx += Math.Sign(yaw) * nearSide * absYaw * (4.0 * cheekCurve);
            // Chin tip follows the turn cleanly
            dx += 13.0 * yaw * chinWeight * (1 - 0.55 * Math.Abs(nx));

            // Pitch: chin lifts slightly on look-up, drops gently on look-down
            double dy = -11.0 * pitch * (0.25 + 0.75 * ny);
            // Subtle vertical arc on far jaw when turning
            dy -= 3.5 * absYaw * farSide * cheekCurve;

            vertices[i] = new Point(p.X + dx, p.Y + dy);
        }
        rasterizer.Update();
    }

    private static double Smooth(double v)
    {
        double x = Math.Clamp(v, 0, 1);
        return x * x * (3 - 2 * x);
    }
}
