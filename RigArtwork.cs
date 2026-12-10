using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal static class RigArtwork
{
    private const string Prefix = "DragonPet.Rig.";
    private static readonly Dictionary<string, Plate> Parts = Load();

    internal static Plate Get(string name) => Parts[name];

    private static Dictionary<string, Plate> Load()
    {
        var parts = new Dictionary<string, Plate>(StringComparer.Ordinal);
        var sheets = new Dictionary<string, BitmapSource>(StringComparer.Ordinal);
        using Stream index = Resource("placement.json");
        using JsonDocument document = JsonDocument.Parse(index);
        foreach (JsonElement item in document.RootElement.EnumerateArray())
        {
            string name = item.GetProperty("name").GetString()!;
            string source = item.TryGetProperty("source", out var sheet) ? sheet.GetString()! : name;
            if (!sheets.TryGetValue(source, out var image))
            {
                using Stream stream = Resource(source + ".png");
                image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                image.Freeze();
                sheets.Add(source, image);
            }
            if (item.TryGetProperty("frame", out var frame))
            {
                var rect = new Int32Rect(frame[0].GetInt32(), frame[1].GetInt32(), frame[2].GetInt32(), frame[3].GetInt32());
                int stride = rect.Width * 4;
                var pixels = new byte[stride * rect.Height];
                var surface = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
                surface.CopyPixels(rect, pixels, stride, 0);
                image = BitmapSource.Create(rect.Width, rect.Height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
                image.Freeze();
            }
            double width = item.TryGetProperty("width", out var w) ? w.GetDouble() : image.PixelWidth;
            double height = item.TryGetProperty("height", out var h) ? h.GetDouble() : image.PixelHeight;
            parts.Add(name, new Plate(image, new Rect(item.GetProperty("x").GetDouble(),
                item.GetProperty("y").GetDouble(), width, height)));
        }
        return parts;
    }

    private static Stream Resource(string name) => typeof(RigArtwork).Assembly.GetManifestResourceStream(Prefix + name)
        ?? throw new InvalidOperationException($"Character layer is missing: {name}");

    internal sealed class Plate(BitmapSource image, Rect bounds)
    {
        private byte[]? alpha;
        internal BitmapSource Image { get; } = image;
        internal Rect Bounds { get; } = bounds;

        internal DrawingGroup Draw(Transform? transform = null)
        {
            var group = new DrawingGroup { Children = { new ImageDrawing(Image, Bounds) } };
            if (transform is not null) group.Transform = transform;
            return group;
        }

        internal bool Hit(Point point)
        {
            int x = (int)Math.Floor((point.X - Bounds.X) * Image.PixelWidth / Bounds.Width);
            int y = (int)Math.Floor((point.Y - Bounds.Y) * Image.PixelHeight / Bounds.Height);
            if (x < 0 || y < 0 || x >= Image.PixelWidth || y >= Image.PixelHeight) return false;
            alpha ??= ReadAlpha();
            return alpha[y * Image.PixelWidth + x] >= 100;
        }

        private byte[] ReadAlpha()
        {
            var bitmap = new FormatConvertedBitmap(Image, PixelFormats.Bgra32, null, 0);
            var bytes = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(bytes, bitmap.PixelWidth * 4, 0);
            var coverage = new byte[bytes.Length / 4];
            for (int i = 0; i < coverage.Length; i++) coverage[i] = bytes[i * 4 + 3];
            return coverage;
        }
    }
}

