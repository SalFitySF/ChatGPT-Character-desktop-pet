using System;

namespace DragonPet;

internal enum Reaction { None, Notice, Head, Body, Wing, Tail, Cowlick, Brooch, LeftEar, RightEar, Horn, TailFlame, TailHappy, Bonk, Wave }

[Flags]
internal enum PetParts { None = 0, Body = 1, Face = 2, Wings = 4, Tail = 8, Cowlick = 16,
    LeftEar = 32, RightEar = 64, Pendant = 128 }

internal sealed class ReactionTimeline
{
    internal const double HornWingThirdStrokeEnd = 1.86;
    internal const double HornWingStrokeEnd = HornWingThirdStrokeEnd + .18;
    internal const double HornWingTipDelay = .06;
    internal const double HornWingHold = .10;
    internal const double HornWingFold = .58;
    internal const double HornWingFoldStart = HornWingStrokeEnd + HornWingTipDelay + HornWingHold;
    internal const double HornWingsDuration = HornWingFoldStart + HornWingFold;
    internal const double HornFaceRecovery = HornWingsDuration + .15;
    internal const double HornDuration = HornFaceRecovery + .60;
    internal const double Cooldown = .5;
    internal const double TailFlameOut = 1.02;
    internal const double BonkDuration = 1.25;

    internal readonly record struct ActionSpec(PetParts Parts, double Duration,
        PetParts Retriggerable = PetParts.None, double? WingsDuration = null)
    {
        public PetParts LockedParts => Parts & ~Retriggerable;

        public double DurationFor(PetParts overlappingParts) =>
            overlappingParts == PetParts.Wings ? WingsDuration ?? Duration : Duration;
    }

    private static readonly Reaction[] Actions = Enum.GetValues<Reaction>();
    private readonly double[] starts = new double[Actions.Length];
    private readonly double[] interruptedFaces = new double[Actions.Length];
    private readonly PetParts[] interruptedParts = new PetParts[Actions.Length];

    public ReactionTimeline()
    {
        Array.Fill(starts, double.NegativeInfinity);
        Array.Fill(interruptedFaces, double.PositiveInfinity);
    }

    internal static ActionSpec Spec(Reaction action) => action switch
    {
        Reaction.Notice => new(PetParts.Body, .62),
        Reaction.Head => new(PetParts.Body | PetParts.Face, .62),
        Reaction.Bonk => new(PetParts.Body | PetParts.Face | PetParts.Cowlick, BonkDuration),
        Reaction.Body => new(PetParts.Body, .62),
        Reaction.Wing => new(PetParts.Wings, 1.15),
        Reaction.Tail => new(PetParts.Tail, 1.75),
        Reaction.TailFlame => new(PetParts.Tail, 2.22),
        Reaction.TailHappy => new(PetParts.Tail | PetParts.Face, 2.48),
        Reaction.Cowlick => new(PetParts.Cowlick | PetParts.Face, 2),
        Reaction.Brooch => new(PetParts.Pendant, 0, PetParts.Pendant),
        Reaction.LeftEar => new(PetParts.LeftEar, 1.45),
        Reaction.RightEar => new(PetParts.RightEar, 1.45),
        Reaction.Horn => new(PetParts.Face | PetParts.Wings, HornDuration, WingsDuration: HornWingsDuration),
        Reaction.Wave => new(PetParts.Body, 2.75),
        _ => default
    };

    internal static Reaction ChooseTail(int percentile) => percentile switch
    {
        < 60 => Reaction.Tail,
        < 85 => Reaction.TailFlame,
        _ => Reaction.TailHappy
    };

    public double Elapsed(Reaction action, double now)
    {
        var parts = Spec(action).LockedParts & ~interruptedParts[(int)action];
        if (now >= interruptedFaces[(int)action]) parts &= ~PetParts.Face;
        return Spec(action).LockedParts != PetParts.None && parts == PetParts.None
            ? double.PositiveInfinity : now - starts[(int)action];
    }

    internal double FaceInterruptedAt(Reaction action) => interruptedFaces[(int)action];

    internal void InterruptHornFace(double now, bool immediate = false) =>
        InterruptFace(Reaction.Horn, immediate ? double.NegativeInfinity : now);

    internal void InterruptFaces(double now)
    {
        foreach (var action in Actions)
        {
            var spec = Spec(action);
            if ((spec.Parts & PetParts.Face) != 0 && Elapsed(action, now) < spec.Duration + Cooldown)
                InterruptFace(action, now);
        }
    }

    internal void InterruptFace(Reaction action, double now) =>
        interruptedFaces[(int)action] = Math.Min(interruptedFaces[(int)action], now);

    public bool TryStart(Reaction action, double now, bool faceAllowed = true)
    {
        if (action == Reaction.None) return false;
        var parts = Spec(action).LockedParts;
        if (!faceAllowed) parts &= ~PetParts.Face;
        if (action == Reaction.Bonk)
        {
            if (Elapsed(Reaction.Bonk, now) < BonkDuration + Cooldown) return false;
            foreach (var other in Actions)
            {
                if (other == Reaction.Bonk) continue;
                var overlap = Spec(other).LockedParts & parts;
                interruptedParts[(int)other] |= overlap & ~PetParts.Face;
                if ((overlap & PetParts.Face) != 0) InterruptFace(other, now);
            }
        }
        else if (IsOccupied(parts, now, Cooldown)) return false;
        if ((parts & PetParts.Body) != 0) starts[(int)Reaction.Notice] = double.NegativeInfinity;
        if (action != Reaction.Horn && (parts & PetParts.Face) != 0) InterruptHornFace(now);
        interruptedFaces[(int)action] = faceAllowed ? double.PositiveInfinity : double.NegativeInfinity;
        interruptedParts[(int)action] = PetParts.None;
        starts[(int)action] = now;
        return true;
    }

    public bool IsOccupied(PetParts parts, double now, double cooldown = 0)
    {
        foreach (var action in Actions)
        {
            // The small hover lift yields immediately to clicks on the body.
            if (action is Reaction.None or Reaction.Notice) continue;
            var spec = Spec(action);
            var overlap = spec.LockedParts & parts & ~interruptedParts[(int)action];
            if (now >= interruptedFaces[(int)action]) overlap &= ~PetParts.Face;
            if (overlap != PetParts.None && Elapsed(action, now) < spec.DurationFor(overlap) + cooldown) return true;
        }
        return false;
    }
}
