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
    private int side;

    // Return the direction of recoil. Test the swept segment so a fast pass can skip the entire head.
    internal int Sample(double now, Point? pointer)
    {
        double dt = now - previousTime;
        var last = previous;
        previous = pointer;
        previousTime = now;
        if (pointer is not Point p || last is null || dt is <= 0 or > .08)
        {
            aboveAt = sideAt = double.NegativeInfinity;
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

        if (now - aboveAt <= .08 && a.Y < Crown && p.Y >= Crown &&
            motion.Y >= MinSpeed * dt && motion.Y >= .7 * Math.Abs(motion.X))
        {
            double offset = a.X + motion.X * (Crown - a.Y) / motion.Y - Center;
            if (Math.Abs(offset) <= 40) return offset > 0 ? -1 : 1;
        }
        if (now - sideAt <= .09 && (a.X - Center) * side > 0 && (p.X - Center) * side <= 0 &&
            Math.Abs(motion.X) >= MinSpeed * dt && Math.Abs(motion.X) > Math.Abs(motion.Y))
        {
            double height = a.Y + motion.Y * (Center - a.X) / motion.X;
            if (height is >= Top and <= Crown + 4) return -side;
        }
        return 0;
    }
}
