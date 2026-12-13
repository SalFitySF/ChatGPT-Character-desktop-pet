using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace DragonPet;

internal sealed class MenuStarlightOverlay : FrameworkElement
{
    private static readonly Geometry StarShape = Geometry.Parse("M0,-1 Q.2,-.24 .8,0 Q.2,.24 0,1 Q-.2,.24 -.8,0 Q-.2,-.24 0,-1Z");
    private static readonly Color CoreWhite = Color.FromRgb(0xFB, 0xF3, 0xFF);
    private static readonly Color BrightLilac = Color.FromRgb(0xE2, 0xC2, 0xFF);
    private static readonly Color MidViolet = Color.FromRgb(0xB4, 0x7A, 0xFF);
    private static readonly Color DeepPurple = Color.FromRgb(0x7D, 0x42, 0xDC);

    private static readonly Brush CoreBrush = FreezeBrush(CoreWhite);
    private static readonly Brush LilacBrush = FreezeBrush(BrightLilac);
    private static readonly Brush VioletBrush = FreezeBrush(MidViolet);
    private static readonly Brush PurpleBrush = FreezeBrush(DeepPurple);
    private static readonly Brush HaloBrush = FreezeHalo();

    private readonly List<Spark> sparks = new(192);
    private readonly Random rng = new();
    private Rect panelRect;
    private readonly LinearGradientBrush ribbon = new()
    {
        MappingMode = BrushMappingMode.Absolute,
        GradientStops =
        {
            new(Color.FromArgb(0, 125, 66, 220), 0),
            new(Color.FromArgb(46, 155, 94, 242), .26),
            new(Color.FromArgb(110, 212, 172, 255), .435),
            new(Color.FromArgb(172, 250, 233, 255), .5),
            new(Color.FromArgb(102, 194, 142, 255), .57),
            new(Color.FromArgb(39, 135, 75, 230), .74),
            new(Color.FromArgb(0, 125, 66, 220), 1)
        }
    };
    private readonly RectangleGeometry shellClip = new() { RadiusX = 19, RadiusY = 19 };
    private double sweepIntensity;
    private bool isClosing;
    private double prevSpawnFront = double.NaN;
    private double spawnBudget;

    private struct Spark
    {
        public double X, Y, Vx, Vy, Age, Life, Size, Angle, Spin;
        public byte Kind; // 0 = white-lilac star, 1 = lilac star, 2 = violet star, 3 = stardust orb
    }

    internal MenuStarlightOverlay()
    {
        IsHitTestVisible = false;
        Focusable = false;
        StarShape.Freeze();
    }

    internal bool HasActiveSparks => sparks.Count > 0;

    internal void Reset()
    {
        sparks.Clear();
        sweepIntensity = 0;
        prevSpawnFront = double.NaN;
        spawnBudget = 0;
        InvalidateVisual();
    }

    internal void Start(bool closing)
    {
        isClosing = closing;
        prevSpawnFront = double.NaN;
        spawnBudget = 0;
    }

    internal void Update(Rect bounds, double front, double intensity, double delta, bool spawn)
    {
        panelRect = bounds;
        shellClip.Rect = bounds;
        Vector diagonal = bounds.TopRight - bounds.BottomLeft;
        double length = Math.Max(1, diagonal.Length);
        Point center = bounds.BottomLeft + diagonal * front;
        Vector halfBand = diagonal * (29 / length);
        ribbon.StartPoint = center - halfBand;
        ribbon.EndPoint = center + halfBand;
        sweepIntensity = Math.Clamp(intensity, 0, 1);

        double drag = Math.Exp(-2.4 * delta);
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            var s = sparks[i];
            s.Age += delta;
            if (s.Age >= s.Life)
            {
                sparks.RemoveAt(i);
                continue;
            }
            s.X += s.Vx * delta;
            s.Y += s.Vy * delta;
            s.Vx *= drag;
            s.Vy = s.Vy * drag - 10 * delta; // gentle upward float
            s.Angle += s.Spin * delta;
            sparks[i] = s;
        }

        if (spawn && bounds.Width > 2 && bounds.Height > 2)
        {
            double previous = double.IsNaN(prevSpawnFront) ? front : prevSpawnFront;
            double startFront = Math.Max(0, Math.Min(previous, front));
            double bandSpan = Math.Min(1, Math.Max(previous, front)) - startFront;
            prevSpawnFront = front;

            if (bandSpan > 0 && TryDiagonalSegment(bounds, Math.Clamp((startFront + front) * 0.5, 0, 1), out Point mid0, out Point mid1))
            {
                double segLen = (mid1 - mid0).Length;
                // Strictly area-proportional spawn budget across the swept diagonal strip -> uniform density left to right
                double bandPx = bandSpan * length;
                spawnBudget += segLen * bandPx * 0.00128;
                int count = (int)spawnBudget;
                spawnBudget -= count;

                if (count > 0)
                {
                    double invLen = (isClosing ? -1 : 1) / length;
                    double dirX = bounds.Width * invLen;
                    double dirY = -bounds.Height * invLen;
                    double baseOffset = rng.NextDouble();

                    for (int i = 0; i < count; i++)
                    {
                        if (sparks.Count >= 320) sparks.RemoveAt(0);
                        // Sample uniformly across both the swept band [startFront, front] and the diagonal segment [0, 1]
                        double tSample = Math.Clamp(startFront + bandSpan * rng.NextDouble(), 0.001, 0.999);
                        if (!TryDiagonalSegment(bounds, tSample, out Point p0, out Point p1))
                        {
                            p0 = mid0;
                            p1 = mid1;
                        }
                        double u = (baseOffset + (i + 0.15 + 0.70 * rng.NextDouble()) / count) % 1.0;
                        double jitterAlong = (rng.NextDouble() - 0.5) * 10;
                        double x = p0.X + (p1.X - p0.X) * u + dirX * jitterAlong;
                        double y = p0.Y + (p1.Y - p0.Y) * u + dirY * jitterAlong;
                        double speed = isClosing ? 18 + rng.NextDouble() * 32 : 10 + rng.NextDouble() * 20;
                        double driftSign = isClosing ? 1.0 : 0.45;
                        sparks.Add(new Spark
                        {
                            X = x,
                            Y = y,
                            Vx = dirX * speed * driftSign + (rng.NextDouble() - 0.5) * 14,
                            Vy = dirY * speed * driftSign - (4 + rng.NextDouble() * 10),
                            Age = 0,
                            Life = isClosing ? 0.17 + rng.NextDouble() * 0.15 : 0.16 + rng.NextDouble() * 0.14,
                            Size = 1.8 + Math.Pow(rng.NextDouble(), 1.7) * 4.4,
                            Angle = rng.NextDouble() * 45,
                            Spin = (rng.NextDouble() - 0.5) * 90,
                            Kind = (byte)(rng.NextDouble() switch
                            {
                                < 0.24 => 0,
                                < 0.56 => 1,
                                < 0.80 => 2,
                                _ => 3
                            })
                        });
                    }
                }
            }
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        // 1. Luminous purple starlight ribbon hugging the diagonal reveal/conceal edge inside the rounded menu silhouette
        if (sweepIntensity > 0.005 && panelRect.Width > 2 && panelRect.Height > 2)
        {
            dc.PushClip(shellClip);
            dc.PushOpacity(sweepIntensity);
            dc.DrawRectangle(ribbon, null, panelRect);
            dc.Pop();
            dc.Pop();
        }

        // 2. Twinkling 4-point purple/lilac stars & glowing stardust along the frontier
        foreach (var s in sparks)
        {
            double p = Math.Clamp(s.Age / s.Life, 0, 1);
            double envelope = Math.Sin(Math.PI * Math.Pow(p, 0.72));
            if (envelope <= 0.01) continue;

            double twinkle = .85 + .15 * Math.Sin(p * Math.PI * 3 + s.Angle);
            // Fade the entire star, including its halo, before it meets the native window edge.
            double clearance = Math.Min(Math.Min(s.X, ActualWidth - s.X), Math.Min(s.Y, ActualHeight - s.Y));
            double scale = s.Size * (0.55 + 0.55 * envelope);
            double radius = s.Kind <= 1 ? scale * 1.9 : scale;
            double edgeFade = Math.Clamp((clearance - radius) / 9, 0, 1);
            double alpha = envelope * twinkle * edgeFade;
            if (alpha < .01) continue;

            // Soft purple halo behind brighter stars
            if (s.Kind <= 1)
            {
                dc.PushOpacity(alpha * 0.55);
                dc.DrawEllipse(HaloBrush, null, new Point(s.X, s.Y), radius, radius);
                dc.Pop();
            }

            dc.PushOpacity(alpha);
            if (s.Kind == 3)
            {
                dc.DrawEllipse(LilacBrush, null, new Point(s.X, s.Y), scale * 0.34, scale * 0.34);
            }
            else
            {
                var mat = Matrix.Identity;
                mat.Scale(scale, scale);
                mat.Rotate(s.Angle);
                mat.Translate(s.X, s.Y);
                dc.PushTransform(new MatrixTransform(mat));
                dc.DrawGeometry(s.Kind == 0 ? PurpleBrush : s.Kind == 1 ? LilacBrush : VioletBrush, null, StarShape);
                if (s.Kind == 0)
                {
                    // Subtle violet tint outline for brightest starlight cores
                    var inner = Matrix.Identity;
                    inner.Scale(0.68, 0.68);
                    dc.PushTransform(new MatrixTransform(inner));
                    dc.DrawGeometry(CoreBrush, null, StarShape);
                    dc.Pop();
                }
                dc.Pop();
            }
            dc.Pop();
        }
    }

    // Intersect the diagonal frontier line ((x - L)*W + (B - y)*H) / (W^2 + H^2) = t with rectangle R.
    private static bool TryDiagonalSegment(Rect r, double t, out Point p0, out Point p1)
    {
        double w = r.Width, h = r.Height;
        double c = t * (w * w + h * h); // target value for (x - L)*w + (B - y)*h
        Span<Point> hits = stackalloc Point[4];
        int count = 0;

        // Left edge: x = L -> (B - y)*h = c -> y = B - c/h
        double yLeft = r.Bottom - c / h;
        if (yLeft >= r.Top - 0.5 && yLeft <= r.Bottom + 0.5) hits[count++] = new Point(r.Left, Math.Clamp(yLeft, r.Top, r.Bottom));

        // Right edge: x = R -> w^2 + (B - y)*h = c -> y = B - (c - w^2)/h
        double yRight = r.Bottom - (c - w * w) / h;
        if (yRight >= r.Top - 0.5 && yRight <= r.Bottom + 0.5) hits[count++] = new Point(r.Right, Math.Clamp(yRight, r.Top, r.Bottom));

        // Top edge: y = T -> (x - L)*w + h^2 = c -> x = L + (c - h^2)/w
        double xTop = r.Left + (c - h * h) / w;
        if (xTop >= r.Left - 0.5 && xTop <= r.Right + 0.5) AddUnique(hits, ref count, new Point(Math.Clamp(xTop, r.Left, r.Right), r.Top));

        // Bottom edge: y = B -> (x - L)*w = c -> x = L + c/w
        double xBottom = r.Left + c / w;
        if (xBottom >= r.Left - 0.5 && xBottom <= r.Right + 0.5) AddUnique(hits, ref count, new Point(Math.Clamp(xBottom, r.Left, r.Right), r.Bottom));

        if (count >= 2)
        {
            p0 = hits[0];
            p1 = hits[1];
            return true;
        }
        p0 = p1 = default;
        return false;
    }

    private static void AddUnique(Span<Point> hits, ref int count, Point candidate)
    {
        for (int i = 0; i < count; i++)
            if ((hits[i] - candidate).LengthSquared < 1.0) return;
        if (count < hits.Length) hits[count++] = candidate;
    }

    private static SolidColorBrush FreezeBrush(Color color)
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
                new GradientStop(Color.FromArgb(0xC0, 0xDF, 0xBA, 0xFF), 0),
                new GradientStop(Color.FromArgb(0x55, 0x9C, 0x62, 0xF5), 0.45),
                new GradientStop(Color.FromArgb(0x00, 0x7A, 0x3D, 0xD8), 1)
            }
        };
        b.Freeze();
        return b;
    }
}
