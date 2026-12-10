using System;
using System.Windows;

namespace DragonPet;

internal sealed class FringeSweep
{
    private readonly Rect area;
    private readonly double center;
    private readonly double entryDistance;
    private Point? previous;
    private double previousTime;
    private double entryTime;
    private int entrySide;

    public FringeSweep(Rect area)
    {
        this.area = area;
        center = area.Left + area.Width / 2;
        entryDistance = area.Width * .31;
    }

    public double Sample(double now, Point? pointer)
    {
        if (pointer is not Point current)
        {
            previous = null;
            entrySide = 0;
            return 0;
        }

        double impulse = 0;
        if (previous is Point last && entrySide != 0 && now - entryTime <= .38)
        {
            double elapsed = now - previousTime;
            Vector travel = current - last;
            // Interpolate the center crossing, including fast sweeps between two frames.
            bool crossed = (last.X - center) * entrySide > 0 && (current.X - center) * entrySide <= 0;
            if (crossed)
            {
                double y = last.Y + (center - last.X) / travel.X * travel.Y;
                if (elapsed is > 0 and <= .10 && y >= area.Top && y <= area.Bottom &&
                    Math.Abs(travel.X) > 1.6 * Math.Abs(travel.Y))
                {
                    double speed = Math.Abs(travel.X) / elapsed;
                    if (speed >= 445)
                    {
                        double force = .45 + .55 * Math.Clamp((speed - 445) / 1350, 0, 1);
                        impulse = Math.Sign(travel.X) * force;
                    }
                }
                entrySide = 0;
            }
        }

        if (Math.Abs(current.X - center) >= entryDistance)
        {
            entrySide = Math.Sign(current.X - center);
            entryTime = now;
        }
        previous = current;
        previousTime = now;
        return impulse;
    }
}
