using System;

namespace DragonPet;

internal static class DampedSpring
{
    internal static void Advance(ref double angle, ref double velocity, double delta, double frequency, double damping)
    {
        if (Math.Abs(angle) < .01 && Math.Abs(velocity) < .06)
        {
            angle = velocity = 0;
            return;
        }
        double oscillation = Math.Sqrt(frequency * frequency - damping * damping);
        double phase = oscillation * delta;
        double sine = Math.Sin(phase), cosine = Math.Cos(phase), decay = Math.Exp(-damping * delta);
        double next = decay * (angle * cosine + (velocity + damping * angle) * sine / oscillation);
        velocity = decay * (velocity * cosine - (damping * velocity + frequency * frequency * angle) * sine / oscillation);
        angle = next;
    }
}
