using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal sealed record StatusSnapshot(BitmapSource Image, Size Size, Point ScreenCorner, double Opacity);

internal sealed class FallingStatusCard : Window
{
    private const double HangTime = .33;
    private const double ReleaseAngle = 24;
    private const uint MoveOnly = 0x0001 | 0x0004 | 0x0010;
    private readonly RotateTransform angle = new();
    private readonly StatusSnapshot card;
    private readonly Size physicalCard;
    private readonly double started, bottom, dpiScale;
    private readonly nint handle;
    private Size windowSize;
    private int lastX = int.MinValue, lastY = int.MinValue;

    public FallingStatusCard(StatusSnapshot snapshot, double now)
    {
        card = snapshot;
        started = now;
        dpiScale = card.Image.DpiY / 96;
        physicalCard = new Size(card.Size.Width * card.Image.DpiX / 96, card.Size.Height * dpiScale);
        Point origin = card.ScreenCorner;
        bottom = NativeMethods.DisplayArea((int)origin.X, (int)origin.Y).Bottom;
        double diagonal = Math.Ceiling(Math.Sqrt(card.Size.Width * card.Size.Width + card.Size.Height * card.Size.Height)) + 4;
        Width = diagonal;
        Height = diagonal;
        Title = "GPT · 掉落状态卡";
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Opacity = 0;
        IsHitTestVisible = false;
        Focusable = false;
        Content = new Grid
        {
            Children =
            {
                new Image
                {
                    Source = card.Image, Width = card.Size.Width, Height = card.Size.Height,
                    Stretch = Stretch.Fill, RenderTransformOrigin = new Point(.5, .5), RenderTransform = angle,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
        handle = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(handle)?.AddHook(TransparentHitTest);
        NativeMethods.MakeClickThrough(handle);
        windowSize = new Size(Width * dpiScale, Height * dpiScale);
        Advance(now);
        Show();
        NativeMethods.MakeClickThrough(handle);
        windowSize = NativeMethods.WindowSize(handle) ?? windowSize;
        lastX = lastY = int.MinValue;
        DpiChanged += (_, _) => windowSize = NativeMethods.WindowSize(handle) ?? windowSize;
        Advance(now);
        Opacity = card.Opacity;
    }

    public bool Advance(double now)
    {
        var pose = GetPose(Math.Max(0, now - started), physicalCard, dpiScale);
        Point center = card.ScreenCorner + pose.Center;
        if (center.Y - pose.VerticalRadius >= bottom) return true;
        angle.Angle = pose.Angle;
        int x = (int)Math.Round(center.X - windowSize.Width / 2);
        int y = (int)Math.Round(center.Y - windowSize.Height / 2);
        if (x == lastX && y == lastY) return false;
        lastX = x;
        lastY = y;
        NativeMethods.SetWindowPos(handle, 0, x, y, 0, 0, MoveOnly);
        return false;
    }

    private static nint TransparentHitTest(nint _, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int nonClientHitTest = 0x0084;
        if (message != nonClientHitTest) return 0;
        handled = true;
        return -1;
    }

    internal static (Vector Center, double Angle, double VerticalRadius) GetPose(double elapsed, Size size, double dpiScale)
    {
        var radius = new Vector(size.Width / 2, size.Height / 2);
        double hanging = Math.Min(elapsed, HangTime);
        double rotation = ReleaseAngle * Math.Pow(hanging / HangTime, 2);
        Vector center = Rotate(radius, rotation);
        double airTime = Math.Max(0, elapsed - HangTime);
        if (airTime > 0)
        {
            double degreesPerSecond = 2 * ReleaseAngle / HangTime;
            double radiansPerSecond = degreesPerSecond * Math.PI / 180;
            var velocity = new Vector(-center.Y * radiansPerSecond, center.X * radiansPerSecond);
            center += velocity * airTime + new Vector(0, .5 * 2050 * dpiScale * airTime * airTime);
            const double angularDrag = .65;
            rotation += degreesPerSecond * (1 - Math.Exp(-angularDrag * airTime)) / angularDrag;
        }
        double angle = rotation * Math.PI / 180;
        return (center, rotation, Math.Abs(Math.Sin(angle)) * radius.X + Math.Abs(Math.Cos(angle)) * radius.Y);
    }

    private static Vector Rotate(Vector v, double degrees)
    {
        double radians = degrees * Math.PI / 180;
        double cosine = Math.Cos(radians), sine = Math.Sin(radians);
        return new Vector(v.X * cosine - v.Y * sine, v.X * sine + v.Y * cosine);
    }
}
