using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal static class HairArtwork
{
    internal static readonly BitmapSource Back = LoadBack();
    internal static readonly Rect Bounds = new(96, 146, Back.PixelWidth * .78, Back.PixelHeight * .78);
    private static readonly byte[] BackAlpha = ReadAlpha();

    internal static readonly Rect ShoulderBounds = new(280, 540, 177, 318);
    internal static readonly Rect OtherShoulderBounds = new(590, 540, 175, 318);

    // Trace each of the two original face-side locks, including their separate curved tips.
    internal static readonly Geometry ShoulderLock = Shape(
        "M 339,547 C 359,568 380,581 407,595 C 425,615 442,639 445,665 " +
        "C 448,693 427,714 400,729 C 386,737 376,751 370,772 " +
        "C 366,785 373,801 383,807 L 366,829 C 349,836 334,834 321,831 " +
        "C 306,829 294,815 298,791 C 301,769 316,747 334,725 " +
        "L 349,711 C 328,712 307,703 298,688 C 288,668 295,648 303,634 " +
        "Q 302,630 298,630 Q 314,626 313,638 C 309,649 297,672 317,691 " +
        "Q 321,696 328,698 C 352,690 369,670 369,647 " +
        "C 369,619 355,598 345,582 Q 339,567 339,547 Z");

    internal static readonly Geometry OtherShoulderLock = Shape(
        "M 710,548 C 687,568 662,584 636,595 C 618,613 607,638 604,664 " +
        "C 602,693 624,715 651,730 C 671,745 684,766 684,786 " +
        "Q 684,800 672,807 L 685,827 C 700,835 723,835 739,814 " +
        "C 753,794 743,770 729,748 C 715,731 704,721 693,708 " +
        "C 717,707 737,694 745,674 C 751,658 745,643 738,633 " +
        "Q 741,630 752,632 C 742,624 724,625 726,637 " +
        "C 731,651 745,675 726,688 C 712,693 685,680 673,666 " +
        "C 659,649 662,626 674,604 C 686,585 704,576 710,548 Z");

    internal static bool HitsBack(Point source)
    {
        if (!Bounds.Contains(source)) return false;
        int x = (int)((source.X - Bounds.Left) * Back.PixelWidth / Bounds.Width);
        int y = (int)((source.Y - Bounds.Top) * Back.PixelHeight / Bounds.Height);
        return x < Back.PixelWidth && y < Back.PixelHeight && BackAlpha[y * Back.PixelWidth + x] > 100;
    }

    private static BitmapSource LoadBack()
    {
        using Stream resource = typeof(HairArtwork).Assembly.GetManifestResourceStream("DragonPet.RearHair.png")
            ?? throw new InvalidOperationException("Embedded rear-hair artwork is missing.");
        var frame = BitmapFrame.Create(resource, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }

    private static byte[] ReadAlpha()
    {
        var bitmap = new FormatConvertedBitmap(Back, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        var alpha = new byte[pixels.Length / 4];
        for (int i = 0; i < alpha.Length; i++) alpha[i] = pixels[i * 4 + 3];
        return alpha;
    }

    private static Geometry Shape(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }
}

