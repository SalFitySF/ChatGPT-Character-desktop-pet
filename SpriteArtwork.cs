using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal sealed class SpriteArtwork
{
    private readonly byte[] pixels;
    public BitmapSource Image { get; }
    public int Width => Image.PixelWidth;
    public int Height => Image.PixelHeight;
    public (int Left, int Right) OpaqueHorizontalBounds { get; }

    private SpriteArtwork(BitmapSource image, byte[] pixels)
    {
        Image = image;
        this.pixels = pixels;
        int left = Width, right = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < left; x++)
            {
                if (!IsOpaque(x, y)) continue;
                left = x;
                break;
            }
            for (int x = Width - 1; x >= right; x--)
            {
                if (!IsOpaque(x, y)) continue;
                right = x + 1;
                break;
            }
        }
        OpaqueHorizontalBounds = left < right ? (left, right) : (0, Width);
    }

    public static SpriteArtwork Load(int width, int height)
    {
        using Stream resource = typeof(SpriteArtwork).Assembly.GetManifestResourceStream("DragonPet.Character.png")
            ?? throw new InvalidOperationException("Embedded GPT character art is missing.");
        var frame = BitmapFrame.Create(resource, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        if (frame.PixelWidth != width || frame.PixelHeight != height)
            throw new InvalidOperationException("Character dimensions do not match the animation layers.");
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        int stride = width * 4;
        var pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);
        RemoveStickerBorder(pixels, width, height);
        var cleaned = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        var image = new FormatConvertedBitmap(cleaned, PixelFormats.Pbgra32, null, 0);
        image.Freeze();
        return new SpriteArtwork(image, pixels);
    }

    public bool IsOpaque(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height &&
        pixels[(y * Width + x) * 4 + 3] > 100;

    public BitmapSource BuildShadow()
    {
        var tinted = (byte[])pixels.Clone();
        Tint(tinted);
        var bitmap = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, tinted, Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    public static BitmapSource BuildShadow(BitmapSource source)
    {
        var straight = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = source.PixelWidth * 4;
        var tinted = new byte[stride * source.PixelHeight];
        straight.CopyPixels(tinted, stride, 0);
        Tint(tinted);
        return MakeBitmap(new Int32Rect(0, 0, source.PixelWidth, source.PixelHeight), tinted);
    }

    public (BitmapSource Texture, BitmapSource Shadow) BuildTailTexture(Int32Rect bounds, Geometry visibleTail,
        Geometry root, Geometry outlineAtRoot)
    {
        var tailCoverage = Rasterize(bounds, visibleTail);
        var outlineCoverage = Rasterize(bounds, outlineAtRoot);
        var texture = PaintTailRoot(bounds, root);
        const int gownInkWidth = 11;
        for (int y = 0; y < bounds.Height; y++)
        {
            int row = y * bounds.Width * 4;
            int source = ((y + bounds.Y) * Width + bounds.X) * 4;
            int first = 0;
            while (first < bounds.Width && tailCoverage[row + first * 4 + 3] < 128) first++;
            if (first == bounds.Width) continue;

            // Use original scales on the visible side. The hidden root has its own overlapping scales.
            double upperJoin = Math.Clamp((1150 - bounds.Y - y) / 32.0, 0, 1);
            int join = Math.Min(first + gownInkWidth + (int)Math.Round(30 * upperJoin), bounds.Width - 1);
            for (int x = first; x < bounds.Width; x++)
            {
                int target = row + x * 4;
                int original = source + x * 4;
                double coverage = tailCoverage[target + 3] * pixels[original + 3] / (255.0 * 255.0);
                bool outline = outlineCoverage[target + 3] >= 128;
                int rootAlpha = texture[target + 3];
                if (!outline && rootAlpha > 0)
                    coverage *= Ease(Math.Clamp((x - join) / 13.0, 0, 1));
                if (coverage == 0) continue;
                double rootWeight = rootAlpha / 255.0 * (1 - coverage);
                double alpha = coverage + rootWeight;
                for (int channel = 0; channel < 3; channel++)
                    texture[target + channel] = (byte)Math.Round(
                        (pixels[original + channel] * coverage + texture[target + channel] * rootWeight) / alpha);
                texture[target + 3] = (byte)Math.Round(alpha * 255);
            }
        }
        var shadow = (byte[])texture.Clone();
        Tint(shadow);
        return (MakeBitmap(bounds, texture), MakeBitmap(bounds, shadow));
    }

    private static byte[] PaintTailRoot(Int32Rect bounds, Geometry root)
    {
        var shadow = DragonArt.Color("#E6D6F5");
        var ink = new Pen(DragonArt.Color("#BAA5D9"), 2.05) { LineJoin = PenLineJoin.Round };
        var shades = new[]
        {
            new LinearGradientBrush(Color.FromRgb(251, 246, 255), Color.FromRgb(231, 216, 247), 75),
            new LinearGradientBrush(Color.FromRgb(249, 244, 254), Color.FromRgb(224, 206, 244), 75),
            new LinearGradientBrush(Color.FromRgb(243, 234, 252), Color.FromRgb(217, 197, 239), 75)
        };
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
            dc.PushClip(root);
            dc.DrawGeometry(shadow, null, root);
            for (int row = 7; row >= 0; row--)
            {
                double cy = 1133 + row * 27;
                for (int column = 0; column < 6; column++)
                {
                    double cx = 700 + column * 43 + (row % 2) * 20;
                    double tilt = 8 - .045 * (cy - 1133) + .018 * (cx - 770);
                    var scale = new StreamGeometry();
                    using (var shape = scale.Open())
                    {
                        shape.BeginFigure(new Point(cx - 24, cy - 14), true, true);
                        shape.BezierTo(new Point(cx - 8, cy - 22), new Point(cx + 14, cy - 19),
                            new Point(cx + 24, cy - 8 + tilt), true, true);
                        shape.BezierTo(new Point(cx + 21, cy + 6 + tilt), new Point(cx + 9, cy + 17),
                            new Point(cx - 1, cy + 20), true, true);
                        shape.BezierTo(new Point(cx - 12, cy + 16), new Point(cx - 21, cy + 2),
                            new Point(cx - 24, cy - 14), true, true);
                    }
                    dc.DrawGeometry(shades[Math.Min(2, (row + column % 2) / 3)], ink, scale);
                }
            }
        }
        var bmp = new RenderTargetBitmap(bounds.Width, bounds.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var straight = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
        var bytes = new byte[bounds.Width * bounds.Height * 4];
        straight.CopyPixels(bytes, bounds.Width * 4, 0);
        return bytes;
    }


    private static void Tint(byte[] tinted)
    {
        for (int i = 0; i < tinted.Length; i += 4)
        {
            tinted[i] = (byte)(tinted[i] * .68 + 25);
            tinted[i + 1] = (byte)(tinted[i + 1] * .51 + 16);
            tinted[i + 2] = (byte)(tinted[i + 2] * .56 + 18);
        }
    }

    public BitmapSource BuildFringeTexture(Int32Rect rect, Geometry silhouette)
    {
        var texture = Rasterize(rect, silhouette);
        for (int row = 0; row < rect.Height; row++)
        {
            int start = ((rect.Y + row) * Width + rect.X) * 4;
            for (int column = 0; column < rect.Width; column++)
            {
                int source = start + column * 4;
                int target = (row * rect.Width + column) * 4;
                int red = pixels[source + 2], green = pixels[source + 1], blue = pixels[source];
                // The edge pixel can contain a mix of pale hair and baked forehead color.
                // Only the hair and its purple ink belong in the moving plate.
                double skin = FringeSkin(red, green, blue);
                texture[target] = (byte)blue;
                texture[target + 1] = (byte)green;
                texture[target + 2] = (byte)red;
                texture[target + 3] = (byte)Math.Round(texture[target + 3] * (1 - skin) * pixels[source + 3] / 255.0);
            }
        }
        return MakeBitmap(rect, texture);
    }

    public (BitmapSource Mask, BitmapSource ShadowedSkin) BuildFringeBacking(Int32Rect rect, Geometry opening, Geometry eyes)
    {
        var mask = Rasterize(rect, opening);
        var eyeMask = Rasterize(rect, eyes);
        var feathered = new byte[mask.Length];
        var shadowed = new byte[rect.Height * 4];
        for (int row = 0; row < rect.Height; row++)
        {
            int y = rect.Y + row;
            double softRoot = Ease(Math.Clamp((y - 430) / 17.0, 0, 1));
            double density = AttackShadowDensity(y) / 255.0;
            shadowed[row * 4] = (byte)Math.Round(234 * (1 - density) + 87 * density);
            shadowed[row * 4 + 1] = (byte)Math.Round(240 * (1 - density) + 36 * density);
            shadowed[row * 4 + 2] = (byte)Math.Round(253 * (1 - density) + 59 * density);
            shadowed[row * 4 + 3] = 255;
            for (int column = 0; column < rect.Width; column++)
            {
                int target = (row * rect.Width + column) * 4;
                // Feather the perimeter of the old fringe as one shape, so the baked outline
                // cannot show through as a row of isolated pixels when the locks move away.
                int coverage = 0;
                for (int y2 = Math.Max(0, row - 2); y2 <= Math.Min(rect.Height - 1, row + 2); y2++)
                    for (int x2 = Math.Max(0, column - 2); x2 <= Math.Min(rect.Width - 1, column + 2); x2++)
                        coverage += mask[(y2 * rect.Width + x2) * 4 + 3];
                feathered[target + 3] = (byte)Math.Round(coverage / 25.0 * softRoot * (1 - eyeMask[target + 3] / 255.0));
            }
        }
        return (MakeBitmap(rect, feathered), MakeBitmap(new Int32Rect(0, 0, 1, rect.Height), shadowed));
    }

    private static double FringeSkin(int red, int green, int blue) =>
        Math.Clamp((red - blue - 3) / 7.0, 0, 1) * Math.Clamp((red - green - 2) / 5.0, 0, 1) *
        Math.Clamp((red - 100) / 50.0, 0, 1);

    public BitmapSource BuildClosedEyePlate(Int32Rect rect, Geometry eyes, Geometry exposedFace)
    {
        const int feather = 8;
        int stride = rect.Width * 4;
        var eyeMask = Rasterize(rect, eyes);
        var faceMask = Rasterize(rect, exposedFace);
        var result = new byte[eyeMask.Length];
        for (int row = feather; row < rect.Height - feather; row++)
        {
            int y = rect.Y + row;
            for (int column = feather; column < rect.Width - feather; column++)
            {
                int target = row * stride + 4 * column;
                int x = rect.X + column;
                int source = (y * Width + x) * 4;
                if (pixels[source + 3] == 0) continue;
                double edge = eyeMask[target + 3] / 255.0;
                if (edge < 1)
                {
                    for (int dy = -feather; dy <= feather; dy++)
                    for (int dx = -feather; dx <= feather; dx++)
                    {
                        int distance = dx * dx + dy * dy;
                        if (distance >= feather * feather) continue;
                        double reach = 1 - Math.Sqrt(distance) / feather;
                        double cover = eyeMask[target + dy * stride + dx * 4 + 3] / 255.0;
                        edge = Math.Max(edge, cover * Ease(reach));
                    }
                }
                if (edge == 0) continue;

                double skin = faceMask[target + 3] / 255.0;
                double cheek = Math.Max(0, 1 - Math.Min(Math.Abs(x - 439), Math.Abs(x - 607)) / 57.0);
                double warm = Ease(Math.Clamp((y - 518) / 40.0, 0, 1)) * cheek;
                int hairSample = source;
                if (skin < 1 && (pixels[source + 1] < 209 || pixels[source + 2] + 7 < pixels[source]))
                    hairSample = CleanHairSample(column, row, source);
                double borderInk = Ease(Math.Clamp((skin - .2) * 4, 0, 1)) *
                    Ease(Math.Clamp((.83 - skin) * 4, 0, 1));
                for (int channel = 0; channel < 3; channel++)
                {
                    double skinTone = channel switch { 0 => 235 - 12 * warm, 1 => 240 - 10 * warm, _ => 253 };
                    double value = pixels[hairSample + channel] * (1 - skin) + skinTone * skin;
                    result[target + channel] = (byte)Math.Round(value * (1 - .62 * borderInk));
                }
                result[target + 3] = (byte)Math.Round(edge * pixels[source + 3]);
            }
        }
        return MakeBitmap(rect, result);

        int CleanHairSample(int column, int row, int source)
        {
            for (int distance = 2; distance <= 28; distance += 2)
            {
                foreach (var (dx, dy) in HairDirections)
                {
                    int x = column + dx * distance, y = row + dy * distance;
                    if (x < 0 || x >= rect.Width || y < 0 || y >= rect.Height) continue;
                    int matte = y * stride + x * 4;
                    if (eyeMask[matte + 3] != 0 || faceMask[matte + 3] > 32) continue;
                    int pixel = source + (dy * Width + dx) * distance * 4;
                    if (pixels[pixel + 3] > 240 && pixels[pixel + 1] >= 174 && pixels[pixel + 2] <= pixels[pixel] + 5)
                        return pixel;
                }
            }
            return source;
        }
    }

    private static readonly (int X, int Y)[] HairDirections = [(0, -1), (-1, 0), (1, 0), (0, 1)];

    public BitmapSource BuildUnblushedPlate(Int32Rect rect, Geometry exposedFace)
    {
        var faceMask = Rasterize(rect, exposedFace);
        var skin = new byte[faceMask.Length];
        for (int row = 0; row < rect.Height; row++)
        {
            int y = rect.Y + row;
            for (int column = 0; column < rect.Width; column++)
            {
                int x = rect.X + column;
                int target = (row * rect.Width + column) * 4;
                double cheek = Math.Min(Math.Abs(x - 438), Math.Abs(x - 607)) / 54.0;
                double vertical = (y - 569) / 32.0;
                double feather = 1 - Ease(Math.Clamp((cheek * cheek + vertical * vertical - .38) / .6, 0, 1));
                skin[target] = 233;
                skin[target + 1] = 239;
                skin[target + 2] = 253;
                skin[target + 3] = (byte)Math.Round(faceMask[target + 3] * feather);
            }
        }
        return MakeBitmap(rect, skin);
    }

    public BitmapSource BuildFaceShadow(Int32Rect rect, Geometry exposedFace)
    {
        var face = Rasterize(rect, exposedFace);
        var lip = Rasterize(rect, exposedFace.GetWidenedPathGeometry(new Pen(Brushes.White, 23)));
        var shadow = new byte[face.Length];
        for (int row = 0; row < rect.Height; row++)
        {
            int y = rect.Y + row;
            double density = AttackShadowDensity(y);
            for (int column = 0; column < rect.Width; column++)
            {
                int target = (row * rect.Width + column) * 4;
                int source = (y * Width + rect.X + column) * 4;
                // Only warm skin fills a missed edge under the bangs. The traced core has no holes.
                double cover = face[target + 3];
                if (lip[target + 3] > cover)
                {
                    double nearbySkin = Math.Max(Math.Min(Warmth(source - 8), Warmth(source + 8)),
                        Math.Min(Warmth(source - Width * 8), Warmth(source + Width * 8)));
                    cover = Math.Max(cover, lip[target + 3] * Math.Max(Warmth(source), nearbySkin));
                }
                shadow[target] = 87;
                shadow[target + 1] = 36;
                shadow[target + 2] = 59;
                shadow[target + 3] = (byte)Math.Round(density * cover * pixels[source + 3] / (255.0 * 255));
            }
        }
        return MakeBitmap(rect, shadow);

        double Warmth(int source) => Math.Clamp((pixels[source + 2] - pixels[source] - 2) / 7.0, 0, 1) *
            Math.Clamp((pixels[source + 2] - pixels[source + 1] - 1) / 4.0, 0, 1);
    }

    private static double AttackShadowDensity(int y) => 186 - 20 * Math.Clamp((y - 386) / 94.0, 0, 1) -
        58 * Ease(Math.Clamp((y - 480) / 68.0, 0, 1)) - 108 * Ease(Math.Clamp((y - 548) / 32.0, 0, 1));

    private static byte[] Rasterize(Int32Rect rect, Geometry geometry)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new TranslateTransform(-rect.X, -rect.Y));
            context.DrawGeometry(Brushes.White, null, geometry);
        }
        var mask = new RenderTargetBitmap(rect.Width, rect.Height, 96, 96, PixelFormats.Pbgra32);
        mask.Render(visual);
        var pixels = new byte[rect.Width * rect.Height * 4];
        mask.CopyPixels(pixels, rect.Width * 4, 0);
        return pixels;
    }

    private static BitmapSource MakeBitmap(Int32Rect rect, byte[] data)
    {
        var bitmap = BitmapSource.Create(rect.Width, rect.Height, 96, 96, PixelFormats.Bgra32, null, data, rect.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static double Ease(double value) => value * value * (3 - 2 * value);

    private static void RemoveStickerBorder(byte[] pixels, int width, int height)
    {
        int length = width * height;
        var state = new byte[length];
        const byte outline = 1;
        const byte exterior = 2;
        for (int y = 1; y < height - 1; y++)
        {
            for (int x = 1; x < width - 1; x++)
            {
                int index = y * width + x;
                if (!IsInk(index)) continue;
                // Bridge one-pixel breaks in the dark outer ink before traversing the border.
                state[index - width] = state[index + width] = outline;
                state[index - 1] = state[index] = state[index + 1] = outline;
            }
        }

        var queue = new int[length];
        int read = 0, pending = 0;
        for (int index = 0; index < length; index++)
            if (pixels[index * 4 + 3] <= 6) Visit(index);
        while (read < pending)
        {
            int index = queue[read++];
            int x = index % width;
            if (x > 0) Visit(index - 1);
            if (x < width - 1) Visit(index + 1);
            if (index >= width) Visit(index - width);
            if (index < length - width) Visit(index + width);
        }

        // A source update with an open contour must never erase the inside of the character.
        if (state[(height / 2) * width + width / 2] == exterior) return;
        for (int index = 0; index < length; index++)
        {
            int bgra = index * 4;
            if (state[index] == exterior)
            {
                pixels[bgra + 3] = 0;
                continue;
            }
            if (state[index] != outline || IsInk(index) || !TouchesOutside(index)) continue;

            // The guard pixels can still contain the original opaque white sticker matte.
            // Tint this narrow strip from the ink instead of resampling the white into the edge.
            pixels[bgra] = 49;
            pixels[bgra + 1] = 22;
            pixels[bgra + 2] = 25;
            pixels[bgra + 3] = (byte)(pixels[bgra + 3] / 4);
        }

        bool IsInk(int index)
        {
            int bgra = index * 4;
            return pixels[bgra + 3] >= 96 && pixels[bgra + 2] <= 105 && pixels[bgra + 1] <= 92;
        }

        bool TouchesOutside(int index)
        {
            int x = index % width;
            return (x > 0 && state[index - 1] == exterior) ||
                (x < width - 1 && state[index + 1] == exterior) ||
                (index >= width && state[index - width] == exterior) ||
                (index < length - width && state[index + width] == exterior);
        }

        void Visit(int index)
        {
            if (state[index] != 0) return;
            state[index] = exterior;
            queue[pending++] = index;
        }
    }
}
