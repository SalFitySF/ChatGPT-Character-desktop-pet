using System.Windows;

namespace DragonPet;

internal sealed class TailSurface(RigArtwork.Plate plate, SpriteMesh.Section[] bindRows, Point tip)
    : SpriteSurface(plate, bindRows, Stage(plate.Bounds), .72, samplesPerSpan: 4, tracking: tip)
{
    internal Point Tip => TrackedPosition;

    private static Rect Stage(Rect bounds) =>
        new(bounds.Left - 410, bounds.Top - 165, bounds.Width + 865, bounds.Height + 354);
}
