using System;
using System.Windows;

namespace DragonPet;

internal sealed class EdgeRebound
{
    private readonly Axis horizontal;
    private readonly Axis vertical;

    private EdgeRebound(Axis horizontal, Axis vertical)
    {
        this.horizontal = horizontal;
        this.vertical = vertical;
    }

    internal double Duration => Math.Max(horizontal.Duration, vertical.Duration);
    internal double SettlingTime => vertical.Duration > 0 ? vertical.Duration : horizontal.Duration;

    internal static EdgeRebound? Start(Point released, Rect limits, double dpi)
    {
        var horizontal = Axis.Start(released.X, limits.Left, limits.Right, dpi, vertical: false);
        var vertical = Axis.Start(released.Y, limits.Top, limits.Bottom, dpi, vertical: true);
        if (vertical.Drops && vertical.Duration > 0 && horizontal.Travel > 0)
        {
            horizontal = horizontal.CoastFromRelease(vertical.Duration, limits.Width);
        }
        else if (vertical.Jump && vertical.TravelTime > 0 && horizontal.Travel > 0)
        {
            horizontal = horizontal.CoastUntilSettled(vertical.TravelTime, limits.Width);
            double launchTime = Math.Max(horizontal.SpringTime, vertical.SpringTime);
            horizontal = horizontal with { SpringTime = launchTime };
            vertical = vertical with { SpringTime = launchTime };
        }
        return horizontal.Duration > 0 || vertical.Duration > 0 ? new EdgeRebound(horizontal, vertical) : null;
    }

    internal Point PositionAt(double elapsed)
    {
        elapsed = Math.Max(0, elapsed);
        return new Point(horizontal.PositionAt(elapsed), vertical.PositionAt(elapsed));
    }

    private readonly record struct Axis(double Edge, int Inward, double Compression, double Travel, double Speed,
        double Acceleration, double SpringTime, double CoastTime, bool Jump, bool Drops = false)
    {
        private double DropDistance => Travel * .68;
        private double DropPeakSpeed => Math.Sqrt(Speed * Speed + 2 * Acceleration * DropDistance);
        private double FallTime => 2 * DropDistance / (Speed + DropPeakSpeed);
        private double LandingTime => 2 * (Travel - DropDistance) / DropPeakSpeed;
        internal double TravelTime => Travel <= 0 ? 0 : Drops ? FallTime + LandingTime : Speed / Acceleration * (Jump ? 2 : 1);
        internal double Duration => SpringTime + CoastTime + TravelTime;

        internal static Axis Start(double released, double minimum, double maximum, double dpi, bool vertical)
        {
            double edge = Math.Clamp(released, minimum, maximum);
            double compression = Math.Abs(released - edge);
            if (compression <= .5) return new Axis(edge, 0, 0, 0, 0, 0, 0, 0, false);

            int inward = Math.Sign(edge - released);
            bool jump = vertical && inward < 0;
            bool drops = vertical && inward > 0;
            var (initialTravel, addedTravel, compressionScale, acceleration) = jump ? (13.0, 135.0, 95.0, 4300.0) :
                drops ? (10.0, 88.0, 58.0, 9400.0) : (13.0, 112.0, 58.0, 2850.0);
            double reach = 1 - Math.Exp(-compression / (dpi * compressionScale));
            double takeoff = 1 - Math.Exp(-compression / (10 * dpi));
            double desired = dpi * (initialTravel * takeoff + addedTravel * reach);
            double travel = Math.Min(maximum - minimum, desired);
            acceleration *= dpi;
            double launchDistance = drops ? compression : travel > 0 ? travel : desired;
            double speed = Math.Sqrt(2 * acceleration * launchDistance);
            double springTime = (drops ? 2 : Math.PI / 2) * compression / speed;
            return new Axis(edge, inward, compression, travel, speed, acceleration, springTime, 0, jump, drops);
        }

        private double SpeedForDistance(double distance, double coastTime) =>
            2 * distance / (Math.Sqrt(coastTime * coastTime + 2 * distance / Acceleration) + coastTime);

        internal Axis CoastFromRelease(double airTime, double available)
        {
            // Top releases already move downward before crossing the desktop edge.
            double speed = Math.Max(Speed, SpeedForDistance(Compression, airTime));
            return (this with { Edge = Edge - Inward * Compression, Compression = 0, Speed = speed })
                .CoastUntilSettled(airTime, available + Compression);
        }

        internal Axis CoastUntilSettled(double airTime, double available)
        {
            // Reserve enough room to coast at a fixed speed and brake after landing.
            double maxSpeed = SpeedForDistance(available, airTime);
            double speed = Math.Min(Speed, maxSpeed);
            double distance = speed * (airTime + speed / (2 * Acceleration));
            return this with { Speed = speed, Travel = Math.Min(available, distance),
                SpringTime = Math.PI * Compression / (2 * speed), CoastTime = airTime };
        }

        internal double PositionAt(double elapsed)
        {
            if (elapsed >= Duration) return Edge + Inward * (Jump ? 0 : Travel);
            if (elapsed < SpringTime)
            {
                double release = Edge - Inward * Compression;
                return Bezier(release, Edge, 0, Inward * Speed, SpringTime, elapsed);
            }
            double travelElapsed = elapsed - SpringTime;
            if (Drops)
            {
                if (travelElapsed <= FallTime)
                    return Bezier(Edge, Edge + DropDistance, Speed, DropPeakSpeed, FallTime, travelElapsed);
                return Bezier(Edge + DropDistance, Edge + Travel, DropPeakSpeed, 0,
                    LandingTime, travelElapsed - FallTime);
            }
            if (Jump)
            {
                double riseTime = TravelTime / 2;
                double apex = Edge + Inward * Travel;
                return travelElapsed < riseTime
                    ? Bezier(Edge, apex, Inward * Speed, 0, riseTime, travelElapsed)
                    : Bezier(apex, Edge, 0, 0, riseTime, travelElapsed - riseTime);
            }
            return Bezier(Edge, Edge + Inward * Travel, Inward * Speed, 0, CoastTime + TravelTime, travelElapsed);
        }

        private static double Bezier(double from, double to, double initialSpeed, double finalSpeed, double duration, double elapsed)
        {
            if (duration <= 0) return to;
            double t = Math.Clamp(elapsed / duration, 0, 1);
            double remaining = 1 - t;
            // Adjacent segments share endpoint speeds. Clamp handles when a work area limits the travel.
            double minimum = Math.Min(from, to);
            double maximum = Math.Max(from, to);
            double first = Math.Clamp(from + initialSpeed * duration / 3, minimum, maximum);
            double second = Math.Clamp(to - finalSpeed * duration / 3, minimum, maximum);
            return remaining * remaining * (remaining * from + 3 * t * first) +
                t * t * (3 * remaining * second + t * to);
        }
    }
}
