using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal sealed class FarewellDissolve : FrameworkElement
{
    private const int GridW = (int)DragonArt.ArtWidth;   // 402
    private const int GridH = (int)DragonArt.ArtHeight;  // 324
    private const double ChestY = 176.0;                 // Chest height in Art coords
    private const double DissolvePreGlow = 0.12;         // Soft foot-glow & initial digits before upward sweep
    private const double DissolveDuration = 3.40;        // Slower constant-speed sweep from feet to top
    private const double AppearPreGlow = 0.08;           // Brief top-glow before startup materialize sweep
    private const double AppearDuration = 1.65;          // Crisp top-to-bottom startup materialize sweep
    private const double MaxTailTime = 1.20;

    private static readonly Typeface DigitFace = new(new FontFamily("Consolas, Cascadia Mono, Segoe UI"),
        FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Brush[] Palette =
    [
        Freeze(Color.FromRgb(0xFA, 0xF1, 0xFF)), // 0: starlight white-lilac
        Freeze(Color.FromRgb(0xE2, 0xC0, 0xFF)), // 1: bright lilac
        Freeze(Color.FromRgb(0xB6, 0x7A, 0xFF)), // 2: vibrant violet
        Freeze(Color.FromRgb(0x88, 0x4A, 0xE2))  // 3: deep purple
    ];
    private static readonly Brush HaloBrush = FreezeHalo();
    private static readonly LinearGradientBrush FrontierCore = FreezeFrontier();
    private static readonly RadialGradientBrush LeftCap = CreateFrontierCap(1);
    private static readonly RadialGradientBrush RightCap = CreateFrontierCap(0);

    private readonly FormattedText[,] glyphs = new FormattedText[Palette.Length, 10];
    private readonly List<DigitParticle> particles = new(180);
    private readonly Random rng = new();
    private byte[]? alphaGrid;
    private double startY = 310, endY = 6;
    private double chestTriggerTime = 1.0;
    private double elapsed, lastCutY;
    private double spawnBudget;
    private double preGlowDuration = DissolvePreGlow;
    private double sweepDuration = DissolveDuration;
    private double sweepEnd = DissolvePreGlow + DissolveDuration;
    private bool isAppear;
    private bool running;
    private double activeCutY;
    private double frontierGlow;

    private struct DigitParticle
    {
        public double X, Y, Vx, Vy, Age, Life, Scale, SwayPhase, FlipAt;
        public int Digit;
        public int Tier;
        public bool Flipped;
    }

    internal FarewellDissolve()
    {
        Width = DragonArt.ArtWidth;
        Height = DragonArt.ArtHeight;
        IsHitTestVisible = false;
        Focusable = false;
        Visibility = Visibility.Collapsed;
        BuildGlyphCache(1.0);
    }

    internal bool IsActive => running;
    internal bool IsAppear => isAppear;
    internal bool IsFinished => running && elapsed >= sweepEnd && (particles.Count == 0 || elapsed >= sweepEnd + MaxTailTime);

    internal double CurrentSmile => isAppear ? 0 : Smooth(Math.Clamp((elapsed - chestTriggerTime) / 0.34, 0, 1));
    internal double CurrentHeadTilt => isAppear ? 0 : 8.2 * Smooth(Math.Clamp((elapsed - (chestTriggerTime - 0.06)) / 0.46, 0, 1));
    // Keep the glow on the sampled silhouette, but let the soft mask clear the entire
    // stage at both ends, including a moving tuft or a tilted head during the farewell.
    internal double CurrentCutY
    {
        get
        {
            const double margin = DragonArt.DissolveFeather + 2;
            double edge = Math.Clamp((startY - endY) / 2, 1, 42);
            double top = Smooth(Math.Clamp(1 - (activeCutY - endY) / edge, 0, 1));
            double bottom = Smooth(Math.Clamp(1 - (startY - activeCutY) / edge, 0, 1));
            return activeCutY - (endY + margin) * top + (GridH - startY + margin) * bottom;
        }
    }

    internal void StartAppear(DragonArt art) => StartCore(art, appear: true);

    internal void Start(DragonArt art) => StartCore(art, appear: false);

    private void StartCore(DragonArt art, bool appear)
    {
        isAppear = appear;
        preGlowDuration = appear ? AppearPreGlow : DissolvePreGlow;
        sweepDuration = appear ? AppearDuration : DissolveDuration;
        sweepEnd = preGlowDuration + sweepDuration;
        CaptureSilhouette(art);
        double span = Math.Max(1.0, startY - endY);
        chestTriggerTime = preGlowDuration + sweepDuration * Math.Clamp((startY - ChestY) / span, 0.2, 0.7);
        particles.Clear();
        elapsed = 0;
        activeCutY = appear ? endY : startY;
        lastCutY = activeCutY;
        spawnBudget = 0;
        frontierGlow = 0;
        running = true;
        Visibility = Visibility.Visible;
        InvalidateVisual();
    }

    internal void Advance(double delta)
    {
        if (!running) return;
        delta = Math.Clamp(delta, 0, 0.05);
        elapsed += delta;

        double cutY = SampleCutY(elapsed);
        activeCutY = cutY;
        double sweepTravel = Math.Abs(cutY - lastCutY);
        lastCutY = cutY;

        // Compute frontier glow intensity (soft fade-in at feet, steady sweep, clean fade-out at top)
        if (elapsed < sweepEnd)
        {
            double fadeIn = Smooth(Math.Clamp(elapsed / preGlowDuration, 0, 1));
            double fadeOut = 1 - Smooth(Math.Clamp((elapsed - (sweepEnd - 0.12)) / 0.12, 0, 1));
            frontierGlow = fadeIn * fadeOut;
        }
        else
        {
            frontierGlow = 0;
        }

        // Update existing rising purple digits
        double drag = Math.Exp(-1.8 * delta);
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.Age += delta;
            if (p.Age >= p.Life)
            {
                particles.RemoveAt(i);
                continue;
            }
            p.X += (p.Vx + Math.Sin(p.Age * 5.2 + p.SwayPhase) * 6.5) * delta;
            p.Y += p.Vy * delta;
            p.Vx *= drag;
            p.Vy -= 10.0 * delta; // gentle buoyant rise
            if (!p.Flipped && p.Age >= p.FlipAt)
            {
                p.Flipped = true;
                p.Digit = PickDigit();
            }
            particles[i] = p;
        }

        // Spawn purple digits: gentle initial sparkle during pre-glow, then steady along constant-speed sweep
        if (elapsed < sweepEnd && alphaGrid is not null)
        {
            double density = elapsed < preGlowDuration ? delta * 55 : sweepTravel * 1.25;
            SpawnAlongRow(cutY, density);
        }

        if (isAppear && IsFinished)
        {
            running = false;
            Visibility = Visibility.Collapsed;
        }

        InvalidateVisual();
    }

    private double SampleCutY(double t)
    {
        if (t <= preGlowDuration) return isAppear ? endY : startY;
        double u = Math.Clamp((t - preGlowDuration) / sweepDuration, 0, 1);
        return isAppear ? endY + (startY - endY) * u : startY + (endY - startY) * u;
    }

    private void SpawnAlongRow(double cutY, double density)
    {
        if (alphaGrid is null || particles.Count >= 240) return;
        int row = Math.Clamp((int)Math.Round(cutY), 0, GridH - 1);
        // Gather opaque x coordinates near this row (check row +/- 2 for robustness on thin hair tips)
        Span<int> candidates = stackalloc int[GridW];
        int found = 0;
        for (int x = 0; x < GridW; x++)
        {
            if (IsOpaqueNear(x, row)) candidates[found++] = x;
        }
        if (found == 0) return;

        // Scale spawn density naturally with the character's width at this height
        double widthFactor = Math.Clamp(found / 95.0, 0.35, 1.85);
        // Carry fractional density across frames, especially on thin tips and high-refresh displays.
        spawnBudget += density * widthFactor;
        int count = (int)spawnBudget;
        spawnBudget -= count;
        count = Math.Min(count, 240 - particles.Count);
        for (int i = 0; i < count; i++)
        {
            // Jitter each digit within its own slice of the visible silhouette.
            int x = candidates[(int)((i + rng.NextDouble()) * found / count)];
            // On startup appear: digits emerge BELOW the purple glow line and stream upward into it to build the character
            double yOffset = isAppear ? 6.0 + rng.NextDouble() * 28.0 : (rng.NextDouble() - 0.5) * 9.0;
            double r = rng.NextDouble();
            particles.Add(new DigitParticle
            {
                X = x + (rng.NextDouble() - 0.5) * 3.0,
                Y = cutY + yOffset,
                Vx = (rng.NextDouble() - 0.5) * 12.0,
                Vy = isAppear ? -(38.0 + rng.NextDouble() * 26.0) : -(22.0 + rng.NextDouble() * 34.0),
                Age = 0,
                Life = isAppear ? 0.34 + rng.NextDouble() * 0.20 : 0.68 + rng.NextDouble() * 0.56,
                Scale = 0.66 + rng.NextDouble() * 0.52,
                SwayPhase = rng.NextDouble() * Math.Tau,
                FlipAt = isAppear ? 0.12 + rng.NextDouble() * 0.16 : 0.16 + rng.NextDouble() * 0.32,
                Digit = PickDigit(),
                Tier = r < 0.24 ? 0 : r < 0.58 ? 1 : r < 0.85 ? 2 : 3,
                Flipped = false
            });
        }
    }

    private bool IsOpaqueNear(int x, int row)
    {
        if (alphaGrid is null) return false;
        if (alphaGrid[row * GridW + x] > 48) return true;
        if (row >= 2 && alphaGrid[(row - 2) * GridW + x] > 48) return true;
        if (row + 2 < GridH && alphaGrid[(row + 2) * GridW + x] > 48) return true;
        return false;
    }

    private int PickDigit()
    {
        // Classic digital feel: rich mix of 0/1 plus 2-9
        return rng.NextDouble() < 0.45 ? rng.Next(2) : rng.Next(10);
    }

    private void CaptureSilhouette(DragonArt art)
    {
        var prevMask = art.OpacityMask;
        art.OpacityMask = null;
        var rtb = new RenderTargetBitmap(GridW, GridH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(art);
        art.OpacityMask = prevMask;

        var pixels = new byte[GridW * GridH * 4];
        rtb.CopyPixels(pixels, GridW * 4, 0);
        alphaGrid = new byte[GridW * GridH];
        int top = GridH - 1, bottom = 0;
        for (int y = 0; y < GridH; y++)
        {
            int rowOff = y * GridW;
            for (int x = 0; x < GridW; x++)
            {
                byte a = pixels[(rowOff + x) * 4 + 3];
                alphaGrid[rowOff + x] = a;
                if (a > 40)
                {
                    if (y < top) top = y;
                    if (y > bottom) bottom = y;
                }
            }
        }
        startY = bottom > top ? Math.Min(GridH - 6, bottom + 4) : 310;
        endY = bottom > top ? Math.Max(6, top - 6) : 8;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        BuildGlyphCache(newDpi.PixelsPerDip);
    }

    private void BuildGlyphCache(double pixelsPerDip)
    {
        for (int t = 0; t < Palette.Length; t++)
        for (int d = 0; d < 10; d++)
        {
            glyphs[t, d] = new FormattedText(
                ((char)('0' + d)).ToString(),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                DigitFace,
                11.5,
                Palette[t],
                pixelsPerDip);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!running) return;

        // 1. Soft purple luminous edge hugging opaque silhouette spans right at the active dissolve line
        if (frontierGlow > 0.01 && alphaGrid is not null)
        {
            int row = Math.Clamp((int)Math.Round(activeCutY), 0, GridH - 1);
            dc.PushOpacity(frontierGlow * 0.85);
            int spanStart = -1;
            for (int x = 0; x <= GridW; x++)
            {
                bool on = x < GridW && IsOpaqueNear(x, row);
                if (on && spanStart < 0)
                {
                    spanStart = x;
                }
                if (!on && spanStart >= 0)
                {
                    double w = x - spanStart;
                    if (w >= 4)
                    {
                        // Match the vertical glow profile at both ends, including narrow hair strands.
                        const double radius = 8.5;
                        double cap = Math.Min(radius, w / 2);
                        double top = activeCutY - radius;
                        dc.DrawRectangle(LeftCap, null, new Rect(spanStart, top, cap, 2 * radius));
                        if (w > 2 * cap)
                            dc.DrawRectangle(FrontierCore, null, new Rect(spanStart + cap, top, w - 2 * cap, 2 * radius));
                        dc.DrawRectangle(RightCap, null, new Rect(x - cap, top, cap, 2 * radius));
                    }
                    spanStart = -1;
                }
            }
            dc.Pop();
        }

        // 2. Rising glowing purple digits (fade smoothly before any window boundary so digits never clip)
        foreach (var p in particles)
        {
            double lifeFrac = Math.Clamp(p.Age / p.Life, 0, 1);
            double fadeIn = Smooth(Math.Clamp(lifeFrac / 0.16, 0, 1));
            double fadeOut = 1 - Smooth(Math.Clamp((lifeFrac - 0.34) / 0.66, 0, 1));
            double alpha = fadeIn * fadeOut;

            // Smoothly fade near top/bottom edges of the stage so digits never get sliced by the window bounds
            double topFade = Smooth(Math.Clamp((p.Y - 2.0) / 28.0, 0, 1));
            double bottomFade = Smooth(Math.Clamp((GridH - 2.0 - p.Y) / 22.0, 0, 1));
            alpha *= topFade * bottomFade;

            if (isAppear)
            {
                // Fade out smoothly as digits enter the purple glow line so they never overlap the built character above
                double belowGlow = Smooth(Math.Clamp((p.Y - (activeCutY - 4.0)) / 16.0, 0, 1));
                alpha *= belowGlow;
            }
            if (alpha <= 0.01) continue;

            // Shift freshly-spawned bright digits gradually into deeper violet as they rise
            int tier = Math.Min(Palette.Length - 1, p.Tier + (lifeFrac > 0.45 ? 1 : 0));
            var glyph = glyphs[tier, p.Digit];
            double halfW = glyph.Width * 0.5;
            double halfH = glyph.Height * 0.5;

            // Subtle purple glow halo behind brighter digits
            if (tier <= 1)
            {
                double haloR = 7.5 * p.Scale;
                dc.PushOpacity(alpha * (tier == 0 ? 0.58 : 0.36));
                dc.DrawEllipse(HaloBrush, null, new Point(p.X, p.Y), haloR, haloR);
                dc.Pop();
            }

            dc.PushOpacity(alpha);
            dc.PushTransform(new MatrixTransform(p.Scale, 0, 0, p.Scale, p.X - halfW * p.Scale, p.Y - halfH * p.Scale));
            dc.DrawText(glyph, new Point(0, 0));
            dc.Pop();
            dc.Pop();
        }
    }

    private static double Smooth(double value) => value * value * (3 - 2 * value);

    private static SolidColorBrush Freeze(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }

    private static RadialGradientBrush FreezeHalo()
    {
        var b = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0xC8, 0xDF, 0xB8, 0xFF), 0),
                new GradientStop(Color.FromArgb(0x52, 0x99, 0x5A, 0xF0), 0.48),
                new GradientStop(Color.FromArgb(0x00, 0x73, 0x35, 0xD2), 1)
            }
        };
        b.Freeze();
        return b;
    }

    private static RadialGradientBrush CreateFrontierCap(double centerX)
    {
        var center = new Point(centerX, .5);
        var cap = new RadialGradientBrush { Center = center, GradientOrigin = center, RadiusX = 1 };
        foreach (var stop in FrontierCore.GradientStops)
            if (stop.Offset >= .5) cap.GradientStops.Add(new GradientStop(stop.Color, 2 * stop.Offset - 1));
        cap.Freeze();
        return cap;
    }

    private static LinearGradientBrush FreezeFrontier()
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x00, 0x7E, 0x42, 0xDD), 0),
                new GradientStop(Color.FromArgb(0x42, 0xA8, 0x6C, 0xFA), 0.30),
                new GradientStop(Color.FromArgb(0x88, 0xDF, 0xBF, 0xFF), 0.50),
                new GradientStop(Color.FromArgb(0x42, 0xA8, 0x6C, 0xFA), 0.70),
                new GradientStop(Color.FromArgb(0x00, 0x7E, 0x42, 0xDD), 1)
            }
        };
        b.Freeze();
        return b;
    }
}
