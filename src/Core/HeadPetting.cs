using System;
using System.Windows;

namespace DragonPet;

// Sample in artwork coordinates, independent of DPI, pet size and render rate.
internal sealed class HeadPetting
{
    private const double HalfWidth = 68, Stroke = 18;
    private const int RequiredStrokes = 3 * 2;
    private const double MotionStep = 2.25, Pause = 1.05, Away = .42;
    private double extreme, lastMotionX, lastMotion, lastContact;
    private int direction, strokes;
    private bool tracking;
    private double blend, lean;

    internal bool Active => strokes >= RequiredStrokes;
    internal bool Repeating => strokes >= 2;
    internal double Weight => IdlePose.Ease(blend);
    internal double Lean => lean * Weight;
    internal double Started { get; private set; }

    internal void Advance(double now, double delta, Point? pointer, bool blocked)
    {
        if (blocked)
        {
            Reset();
            blend = lean = 0;
            return;
        }

        if (tracking && (now - lastMotion > Pause || now - lastContact > Away)) Reset();
        double target = 0;
        if (pointer is Point p)
        {
            double x = p.X - DragonArt.ArtWidth / 2;
            bool onHead = Math.Abs(x) <= HalfWidth && p.Y is >= 12 and <= 75;
            if (onHead || (tracking && Math.Abs(x) <= 85 && p.Y is >= 4 and <= 84))
            {
                lastContact = now;
                target = Math.Clamp(x / 48, -1, 1);
                if (!tracking)
                {
                    tracking = true;
                    extreme = lastMotionX = x;
                    lastMotion = now;
                }
                // Count only a reversal that travels far enough from the previous extreme.
                // Tiny cursor tremors neither count as strokes nor keep the pose alive.
                if (Math.Abs(x - lastMotionX) >= MotionStep)
                {
                    lastMotionX = x;
                    lastMotion = now;
                }
                double travel = x - extreme;
                if (direction * travel > 0) extreme = x;
                else if (Math.Abs(travel) >= Stroke)
                {
                    direction = Math.Sign(travel);
                    extreme = x;
                    if (!Active)
                    {
                        strokes++;
                        if (Active) Started = now;
                    }
                }
            }
        }
        lean += (target - lean) * (1 - Math.Exp(-9 * delta));
        blend = Math.Clamp(blend + (Active ? delta / .25 : -delta / .36), 0, 1);
    }

    private void Reset()
    {
        tracking = false;
        direction = strokes = 0;
    }
}
