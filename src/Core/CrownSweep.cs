using System;
using System.Windows;

namespace DragonPet;

// Coordinates are local to the 402 x 324 stage, before window scaling and DPI.
internal sealed class CrownSweep
{
    private const double Center = DragonArt.ArtWidth / 2;
    private const double Top = 15, Crown = 43;
    private const double MinSpeed = 920;
    private Point? previous;
    private double previousTime;
    private double aboveAt = double.NegativeInfinity, sideAt = double.NegativeInfinity;
    private int side, pendingSide;
    private double pendingAt;

    // Return the direction of recoil. Test the swept segment so a fast pass can skip the entire head.
    internal int Sample(double now, Point? pointer, bool repeating = false)
    {
        double dt = now - previousTime;
        var last = previous;
        previous = pointer;
        previousTime = now;
        if (pointer is not Point p || last is null || dt is <= 0 or > .08)
        {
            aboveAt = sideAt = double.NegativeInfinity;
            pendingSide = 0;
            return 0;
        }

        Point a = last.Value;
        Vector motion = p - a;
        if (a.Y <= Crown - 20) aboveAt = now - dt;
        if (Math.Abs(a.X - Center) >= 32)
        {
            side = Math.Sign(a.X - Center);
            sideAt = now - dt;
        }

        if ((!repeating || a.Y < Top || motion.Y > 2 * Math.Abs(motion.X)) &&
            now - aboveAt <= .08 && a.Y < Crown && p.Y >= Crown &&
            motion.Y >= MinSpeed * dt && motion.Y >= .7 * Math.Abs(motion.X))
        {
            double offset = a.X + motion.X * (Crown - a.Y) / motion.Y - Center;
            if (Math.Abs(offset) <= 40)
            {
                pendingSide = 0;
                return offset > 0 ? -1 : 1;
            }
        }
        // Give a quick horizontal stroke time to turn back before treating it as a hit.
        if (repeating || motion.X * pendingSide < -2) pendingSide = 0;
        if (repeating) return 0;
        if (now - sideAt <= .09 && (a.X - Center) * side > 0 && (p.X - Center) * side <= 0 &&
            Math.Abs(motion.X) >= MinSpeed * dt && Math.Abs(motion.X) > Math.Abs(motion.Y))
        {
            double height = a.Y + motion.Y * (Center - a.X) / motion.X;
            if (height is >= Top and <= Crown + 4)
            {
                pendingSide = -side;
                pendingAt = now;
            }
        }
        if (pendingSide != 0 && (now - pendingAt > .20 || Math.Abs(p.X - Center) > 100))
        {
            int result = pendingSide;
            pendingSide = 0;
            return result;
        }
        return 0;
    }
}
