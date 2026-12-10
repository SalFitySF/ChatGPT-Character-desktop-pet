using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DragonPet;

internal sealed class PendantClicks
{
    internal enum Result { Ignored, Swing, Detach }

    private const double ClickWindow = 3;
    internal const double ReturnDelay = 1;
    internal const double FadeDuration = .46;
    private readonly Queue<double> clicks = new(5);
    private double fadeStart = double.PositiveInfinity;

    internal bool Detached { get; private set; }

    internal Result Click(double now)
    {
        if (Detached) return Result.Ignored;
        while (clicks.TryPeek(out double first) && now - first > ClickWindow) clicks.Dequeue();
        clicks.Enqueue(now);
        if (clicks.Count < 5) return Result.Swing;
        clicks.Clear();
        Detached = true;
        return Result.Detach;
    }

    internal void LeftScreen(double now)
    {
        if (Detached && double.IsPositiveInfinity(fadeStart)) fadeStart = now + ReturnDelay;
    }

    internal double Update(double now)
    {
        if (!Detached) return 1;
        double progress = Math.Clamp((now - fadeStart) / FadeDuration, 0, 1);
        if (now >= fadeStart + FadeDuration)
        {
            Detached = false;
            fadeStart = double.PositiveInfinity;
            return 1;
        }
        return progress * progress * (3 - 2 * progress);
    }
}

internal readonly record struct PendantLaunch(DrawingGroup Artwork, Matrix Placement, Rect Bounds, Point MassCenter,
    double AngularVelocity);

internal sealed class PendantTrajectory
{
    private readonly PendantLaunch launch;
    private readonly Point initialCenter;
    internal double Scale { get; }

    internal PendantTrajectory(PendantLaunch launch)
    {
        this.launch = launch;
        Scale = new Vector(launch.Placement.M11, launch.Placement.M12).Length;
        initialCenter = launch.Placement.Transform(launch.MassCenter);
    }

    internal (Matrix Placement, Point Gaze, Rect Bounds) Sample(double time)
    {
        const double gravity = 6650;
        const double upwardSpeed = 1670;
        const double airResistance = .75;
        double spin = launch.AngularVelocity * (1 - Math.Exp(-airResistance * time)) / airResistance;
        // Move and rotate the captured assembly together about its clasp-weighted center.
        var travel = Scale * new Vector(230 * (1 - Math.Exp(-1.8 * time)),
            time * (gravity * time / 2 - upwardSpeed));
        var placement = launch.Placement;
        placement.RotateAt(spin, initialCenter.X, initialCenter.Y);
        placement.Translate(travel.X, travel.Y);
        return (placement, placement.Transform(ArticulatedPendant.ClaspCenter), Rect.Transform(launch.Bounds, placement));
    }
}

internal sealed class FallingPendant : Window
{
    private readonly PendantTrajectory trajectory;
    private readonly PendantVisual visual;
    private readonly double started;
    private readonly nint handle;
    private Point? lastWindowOrigin;
    private Size frameSize;

    internal Point Gaze { get; private set; }

    internal FallingPendant(PendantLaunch launch, double now)
    {
        trajectory = new(launch);
        visual = new(launch.Artwork);
        started = now;
        Width = Height = Math.Ceiling(430 * trajectory.Scale) + 12;
        Title = "GPT · 掉落挂坠";
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        IsHitTestVisible = false;
        Focusable = false;
        Content = visual;
        Opacity = 0;
        handle = new WindowInteropHelper(this).EnsureHandle();
        NativeMethods.MakeClickThrough(handle);
        ReadSize();
        Advance(now);
        Show();
        NativeMethods.MakeClickThrough(handle);
        DpiChanged += (_, _) => ReadSize();
        ReadSize();
        Advance(now);
        Opacity = 1;
    }

    private void ReadSize()
    {
        frameSize = NativeMethods.WindowSize(handle) ?? new Size(Width, Height);
        lastWindowOrigin = null;
    }

    internal bool Advance(double now)
    {
        var pose = trajectory.Sample(now - started);
        Gaze = pose.Gaze;
        if (pose.Bounds.Top >= NativeMethods.DesktopBottom()) return true;
        var origin = new Point(Math.Round(pose.Bounds.Left + (pose.Bounds.Width - frameSize.Width) / 2),
            Math.Round(pose.Bounds.Top + (pose.Bounds.Height - frameSize.Height) / 2));
        if (origin != lastWindowOrigin)
        {
            NativeMethods.MoveWindow(handle, (int)origin.X, (int)origin.Y);
            lastWindowOrigin = origin;
        }
        Matrix deviceToWindow = Matrix.Identity;
        deviceToWindow.Translate(-origin.X, -origin.Y);
        deviceToWindow.Append(HwndSource.FromHwnd(handle)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity);
        var placement = pose.Placement;
        placement.Append(deviceToWindow);
        visual.SetPose(placement);
        return false;
    }

    private sealed class PendantVisual : FrameworkElement
    {
        private readonly MatrixTransform pose = new();
        private readonly DrawingGroup parts = new();

        internal PendantVisual(DrawingGroup artwork)
        {
            parts.Transform = pose;
            parts.Children.Add(artwork);
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        }

        internal void SetPose(Matrix placement) => pose.Matrix = placement;

        protected override void OnRender(DrawingContext drawingContext) => drawingContext.DrawDrawing(parts);
    }
}
