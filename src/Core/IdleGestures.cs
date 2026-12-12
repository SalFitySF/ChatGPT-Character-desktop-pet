using System;

namespace DragonPet;

internal enum IdleAction { None, Tail, Breeze, Wings, Listen, Doze }

// The art clock pauses during a rebound. No timers, queued clicks or locks on interactive parts.
internal sealed class IdleGestures(Random random)
{
    private readonly IdleAction[] bag = [IdleAction.Tail, IdleAction.Breeze, IdleAction.Wings, IdleAction.Listen, IdleAction.Doze];
    private int remaining;
    private IdleAction current, previous;
    private double started, next = Delay(random);
    private double interrupted = double.PositiveInfinity;
    private static int Delay(Random random) => random.Next(60, 121);

    internal void Yield(double now, bool immediate = false)
    {
        next = Math.Max(next, now + 60);
        if (current == IdleAction.None) return;
        if (immediate) current = IdleAction.None;
        else interrupted = Math.Min(interrupted, now);
    }

    internal IdlePose Advance(double now, bool available)
    {
        if (!available) Yield(now);
        if (current != IdleAction.None &&
            (now - started >= IdlePose.Duration(current) || now - interrupted >= .18))
            current = IdleAction.None;

        if (current == IdleAction.None && available && now >= next)
        {
            if (remaining == 0)
            {
                // Each group contains every gesture once. Avoid a repeat across the boundary.
                remaining = bag.Length;
                do random.Shuffle(bag); while (bag[^1] == previous);
            }
            current = previous = bag[--remaining];
            started = now;
            interrupted = double.PositiveInfinity;
            // The interval is measured between starts, regardless of gesture length.
            next = now + Delay(random);
        }
        if (current == IdleAction.None) return default;
        return new(current, now - started, 1 - IdlePose.Ease((now - interrupted) / .18));
    }
}

internal readonly record struct IdlePose(IdleAction Action, double Time, double Weight)
{
    internal static double Duration(IdleAction action) => action switch
    {
        IdleAction.Tail => ReactionTimeline.Spec(Reaction.TailHappy).Duration,
        IdleAction.Breeze => 4.4,
        IdleAction.Wings => 5.4,
        IdleAction.Listen => 3.1,
        IdleAction.Doze => 3.8,
        _ => 0
    };

    internal PetSpeech Speech => Weight < 1 ? PetSpeech.Normal : Action switch
    {
        IdleAction.Tail => PetSpeech.WatchingTail,
        IdleAction.Breeze => PetSpeech.WindChime,
        IdleAction.Wings => PetSpeech.WingPractice,
        IdleAction.Listen => PetSpeech.Listening,
        IdleAction.Doze => PetSpeech.Sleepy,
        _ => PetSpeech.Normal
    };

    internal static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private double Pulse(double start, double full, double release, double end) =>
        Weight * Ease((Time - start) / (full - start)) * Ease((end - Time) / (end - release));

    // Two gusts. Their signed force drives the springs continuously, unlike a mouse impulse.
    internal double Wind => Action == IdleAction.Breeze ?
        Pulse(0, .52, 2.52, 3.22) * (.35 + .65 * Math.Sin(Time * 5.1 - 1.2)) : 0;

    internal double Wonder => Action == IdleAction.Breeze ? Pulse(.39, .62, 1.18, 1.50) : 0;
    internal double Smile => Action == IdleAction.Breeze ? Pulse(1.54, 1.82, 2.58, 2.91) : 0;
    internal double Nod => Action == IdleAction.Doze ?
        Pulse(.28, 1.98, 2.21, 2.55) - .21 * Pulse(2.46, 2.62, 2.63, 2.99) : 0;
    internal double Startled => Action == IdleAction.Doze ? Pulse(2.28, 2.49, 2.77, 3.25) : 0;
    internal double Closed => Action == IdleAction.Doze ?
        Pulse(.22, .67, .78, 1.02) * .64 + Pulse(1.04, 1.58, 2.24, 2.45) : 0;

    // Gaze leads each pair of strokes and returns to center before the synchronized pair.
    internal double Side => Action switch
    {
        IdleAction.Wings => -Pulse(.03, .32, 1.55, 1.96) + Pulse(1.65, 2.01, 3.23, 3.65),
        IdleAction.Listen => -Pulse(.14, .46, 1.92, 2.56),
        IdleAction.Breeze => Pulse(.28, .65, 3.62, 4.16),
        _ => 0
    };

    internal double Tilt => Action switch
    {
        IdleAction.Breeze => 3.2 * Side - 1.8 * Smile,
        IdleAction.Wings => 3.9 * Side,
        IdleAction.Listen => -6.5 * Pulse(.32, .83, 1.79, 2.76),
        IdleAction.Doze => 4.1 * Nod,
        _ => 0
    };

    internal double Ear(bool right)
    {
        if (Action != IdleAction.Listen) return 0;
        return right ? 7 * Pulse(.77, 1.01, 1.42, 2.04) :
            15 * Pulse(.02, .16, .22, .41) + 11 * Pulse(.41, .56, 1.52, 2.24);
    }

    internal double WingTime(bool right) => Action == IdleAction.Wings ?
        Time - (Time >= 3.58 ? 3.75 : right ? 2.04 : .38) : double.PositiveInfinity;
}
