using System;

namespace DragonPet;

internal sealed class FramePacer
{
    private const double ClockTolerance = .0003;
    private int previousRate;
    private double nextFrame;

    internal bool ShouldRender(TimeSpan renderingTime, int rate)
    {
        if (rate == 0)
        {
            previousRate = 0;
            return true;
        }
        double now = renderingTime.TotalSeconds;
        double interval = 1.0 / rate;
        if (rate != previousRate)
        {
            previousRate = rate;
            nextFrame = now + interval;
            return true;
        }
        if (now + ClockTolerance < nextFrame) return false;
        // Keep a little timing credit after a late signal so uneven refresh intervals can reach
        // the chosen average, without queuing a burst after a long stall.
        nextFrame = Math.Max(nextFrame + interval, now - interval * .5);
        return true;
    }
}
