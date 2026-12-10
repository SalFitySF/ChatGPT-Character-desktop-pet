using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal static class LayeredFrame
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size, Width, Height;
        public ushort Planes, BitCount;
        public int Compression, ImageSize, XPelsPerMeter, YPelsPerMeter, ColorsUsed, ImportantColors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Pair { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blend { public byte Operation, Flags, Alpha, Format; }

    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint source);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint dc, in BitmapHeader header,
        uint usage, out nint pixels, nint section, uint offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint handle);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint handle);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(nint window, nint screenDc,
        in Pair destination, in Pair size, nint sourceDc, in Pair source, uint colorKey, in Blend blend, uint flags);

    internal static bool Present(nint window, Point origin, BitmapSource frame)
    {
        nint dc = CreateCompatibleDC(0);
        if (dc == 0) return false;
        nint bitmap = 0, previous = 0;
        try
        {
            var header = new BitmapHeader { Size = Marshal.SizeOf<BitmapHeader>(), Width = frame.PixelWidth,
                Height = -frame.PixelHeight, Planes = 1, BitCount = 32 };
            bitmap = CreateDIBSection(dc, in header, 0, out nint pixels, 0, 0);
            if (bitmap == 0 || pixels == 0) return false;
            previous = SelectObject(dc, bitmap);
            if (previous == 0 || previous == -1) return false;
            int stride = frame.PixelWidth * 4;
            frame.CopyPixels(Int32Rect.Empty, pixels, stride * frame.PixelHeight, stride);
            var destination = new Pair { X = (int)Math.Round(origin.X), Y = (int)Math.Round(origin.Y) };
            var size = new Pair { X = frame.PixelWidth, Y = frame.PixelHeight };
            Pair source = default;
            var blend = new Blend { Alpha = 255, Format = 1 };
            const uint useAlpha = 2;
            return UpdateLayeredWindow(window, 0, in destination, in size, dc, in source, 0, in blend, useAlpha);
        }
        finally
        {
            if (previous != 0 && previous != -1) SelectObject(dc, previous);
            if (bitmap != 0) DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }
}
