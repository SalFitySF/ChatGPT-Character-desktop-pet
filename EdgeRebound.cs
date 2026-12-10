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
    internal Rect TravelBounds => new(PositionAt(0), new Point(horizontal.Extent, vertical.Extent));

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
        internal double Extent => Edge + Inward * Travel;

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
                double fraction = elapsed / SpringTime;
                // Match the speed at the edge even when the two compressed axes launch together.
                double turn = Math.Pow(fraction, Speed * SpringTime / Compression);
                return Edge - Inward * Compression * (1 - turn);
            }
            if (Drops)
            {
                double fall = elapsed - SpringTime;
                if (fall <= FallTime) return Edge + fall * (Speed + Acceleration * fall / 2);
                double landing = Math.Clamp((fall - FallTime) / LandingTime, 0, 1);
                return Edge + DropDistance + (Travel - DropDistance) * landing * (2 - landing);
            }
            double coast = Math.Min(elapsed - SpringTime, CoastTime);
            double glide = elapsed - SpringTime - coast;
            double distance = Math.Clamp(coast * Speed + glide * (Speed - Acceleration * glide / 2), 0, Travel);
            return Edge + Inward * distance;
        }
    }
}
