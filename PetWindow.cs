using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;

namespace DragonPet;

internal sealed class PetWindow : Window
{
    public const string DisplayName = "GPT";
    private readonly DragonArt art = new();
    private readonly Viewbox artView;
    private readonly TranslateTransform reboundOffset = new();
    private readonly PetSettings settings;
    private readonly PetMenu menu;
    private readonly DispatcherTimer menuTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer save = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly CancellationTokenSource lifetime = new();
    private AccountStatus account = new([], "等待刷新");
    private FallingStatusCard? fallingCard;
    private FallingPendant? fallingPendant;
    private Point? pendantGaze;
    private nint handle;
    private Point? pressed;
    private Point anchor;
    private Reaction pressRegion;
    private bool dragging, pinned, suppressHover, checkingAccount;
    private Point? lastDragPosition;
    private Point queuedCursor;
    private bool motionQueued, menuPlacementQueued;
    private int dpiRevision;
    private long lastMouseDragSample;
    private readonly DragExpression dragExpression = new();
    private EdgeRebound? edgeRebound;
    private ReboundStage? reboundStage;
    private double reboundStarted;
    private bool settleAfterPress;
    private double entered = double.PositiveInfinity;
    private double outside = double.PositiveInfinity;
    private double nextAccount, nextRender;
    private TimeSpan? lastFrame, lastRenderingSignal;
    private readonly FramePacer framePacer = new();
    private bool refreshSurfaceScale = true;

    private sealed class ReboundStage(Point origin, Size windowSize, DpiScale dpi, Point position)
    {
        internal Point Origin { get; } = origin;
        internal Size WindowSize { get; } = windowSize;
        internal DpiScale Dpi { get; } = dpi;
        internal Point Position { get; set; } = position;
    }

    public PetWindow(PetSettings settings)
    {
        this.settings = settings;
        Title = DisplayName;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        artView = new Viewbox { Child = art, Stretch = Stretch.Uniform, Margin = new Thickness(7),
            RenderTransform = reboundOffset };
        Content = new Canvas { Children = { artView } };
        ApplySize();

        menu = new PetMenu(settings, ChangeSettings, HideMenu, Refresh, Close);
        menu.PlacementChanged += QueueMenuPosition;
        menu.SizeChanged += (_, _) => QueueMenuPosition();
        menu.DpiChanged += (_, _) => QueueMenuPosition();
        menu.AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler((_, _) => QueueMenuPosition()), true);
        DpiChanged += (_, _) =>
        {
            dpiRevision++;
            refreshSurfaceScale = true;
            QueueMenuPosition();
        };
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            if (!ShowInTaskbar) NativeMethods.AvoidActivation(handle);
            menu.Owner = this;
        };
        Loaded += (_, _) =>
        {
            PlaceInitially();
            menuTimer.Start();
            CompositionTarget.Rendering += RenderFrame;
        };
        Closing += (_, _) => SettingsSaved();
        Closed += (_, _) =>
        {
            menuTimer.Stop();
            save.Stop();
            CompositionTarget.Rendering -= RenderFrame;
            lifetime.Cancel();
            fallingCard?.Close();
            fallingCard = null;
            fallingPendant?.Close();
            fallingPendant = null;
        };
        menuTimer.Tick += Tick;
        save.Tick += (_, _) => { save.Stop(); SettingsSaved(); };
        art.MouseEnter += (_, _) =>
        {
            entered = clock.Elapsed.TotalSeconds;
            if (pressed is null && edgeRebound is null) art.Trigger(Reaction.Notice);
        };
        art.MouseLeave += (_, _) =>
        {
            entered = double.PositiveInfinity;
            suppressHover = false;
        };
        art.MouseLeftButtonDown += BeginPress;
        art.MouseLeftButtonUp += EndPress;
        art.MouseMove += SampleMouseDrag;
        art.LostMouseCapture += (_, _) =>
        {
            if (pressed is not null) Dispatcher.BeginInvoke(DispatcherPriority.Input, RecoverDragCapture);
        };
        art.MouseRightButtonUp += (_, e) =>
        {
            if (menu.IsVisible && pinned) HideMenu();
            else ShowMenu(true);
            e.Handled = true;
        };
        DisplaySettingsChangedHandler = (_, _) =>
            Dispatcher.BeginInvoke(() =>
            {
                if (handle == 0 || lifetime.IsCancellationRequested) return;
                if (pressed is null)
                {
                    bool wasRebounding = edgeRebound is not null;
                    edgeRebound = null;
                    EndReboundStage();
                    ClampPosition(WindowOrigin());
                    if (wasRebounding) ScheduleSave();
                }
                QueueMenuPosition();
            });
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplaySettingsChangedHandler;
    }

    private EventHandler DisplaySettingsChangedHandler { get; }

    protected override void OnClosed(EventArgs e)
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplaySettingsChangedHandler;
        base.OnClosed(e);
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs rendering || rendering.RenderingTime == lastRenderingSignal) return;
        TimeSpan current = rendering.RenderingTime;
        lastRenderingSignal = current;
        bool draw = framePacer.ShouldRender(current, settings.FrameRate);
        if (!draw && pressed is null && (edgeRebound is null || reboundStage is not null)) return;
        double now = clock.Elapsed.TotalSeconds;
        bool hasCursor = NativeMethods.GetCursorPos(out var cursor);
        var screenPoint = new Point(cursor.X, cursor.Y);
        // Mouse capture and window motion follow the compositor even when an artwork frame is skipped.
        if (hasCursor && pressed is not null) TrackDrag(screenPoint);
        else if (!motionQueued) AdvanceRebound(now, deferMonitorChange: true);
        if (!draw) return;
        double delta = lastFrame is TimeSpan previous ? Math.Clamp((current - previous).TotalSeconds, 0, .1) : 1.0 / 60;
        lastFrame = current;
        if (refreshSurfaceScale)
        {
            refreshSurfaceScale = false;
            art.SetDisplayScale(.82 * settings.Scale * VisualTreeHelper.GetDpi(this).DpiScaleX);
        }
        Point? pointer = hasCursor ? art.PointFromScreen(screenPoint) : null;
        if (fallingPendant is { } pendant)
        {
            bool exited = pendant.Advance(now);
            pendantGaze = pendant.Gaze;
            if (exited)
            {
                fallingPendant = null;
                pendant.Close();
                art.PendantLeftScreen(now);
            }
        }
        art.SetDragFace(dragExpression.At(now, IsRebounding(now)), now, dragExpression.DizzyUntil);
        art.Advance(now, delta, pointer, pointerWind: hasCursor && pressed is null,
            pendantTarget: pendantGaze is Point target ? art.PointFromScreen(target) : null);
        if (art.PendantAvailable) pendantGaze = null;
        menu.SetSpeech(art.Speech);
        menu.AdvanceView();
        if (fallingCard is { } oldCard && oldCard.Advance(now))
        {
            fallingCard = null;
            oldCard.Close();
            menu.SetRefreshLocked(false);
        }
    }

    private void Tick(object? sender, EventArgs e)
    {
        double now = clock.Elapsed.TotalSeconds;
        if (!menu.IsVisible)
        {
            if (!suppressHover && pressed is null && art.IsMouseOver && now - entered >= .55)
                ShowMenu(false);
            return;
        }

        if (dragging || edgeRebound is not null || art.IsMouseOver || menu.IsMouseOver || menu.IsQuotaPreviewActive || menu.IsEditingMessage)
            outside = double.PositiveInfinity;
        else if (double.IsPositiveInfinity(outside))
            outside = now;
        else if (!pinned && !menu.InSettings && !menu.IsTransitioning && now - outside > .55)
        {
            HideMenu();
            return;
        }

        if ((settings.ShowQuota || settings.ShowReset) && !menu.IsQuotaPreviewActive && !checkingAccount && now >= nextAccount)
            ReadAccount();
        if (!dragging && now >= nextRender)
        {
            PresentStatus();
            nextRender = now + 1;
        }
    }

    private async void ReadAccount()
    {
        checkingAccount = true;
        PresentStatus();
        try
        {
            account = await Task.Run(() => ChatStatus.ReadAccountAsync(lifetime.Token));
            nextAccount = clock.Elapsed.TotalSeconds + 60;
        }
        finally
        {
            checkingAccount = false;
            if (!lifetime.IsCancellationRequested) PresentStatus();
        }
    }

    private void Refresh()
    {
        if (!menu.CanRefresh || fallingCard is not null || !(settings.ShowQuota || settings.ShowReset)) return;
        StatusSnapshot? snapshot = menu.CaptureStatus();
        if (snapshot is not null)
        {
            fallingCard = new FallingStatusCard(snapshot, clock.Elapsed.TotalSeconds);
            menu.SetRefreshLocked(true);
        }
        // Keep the live card immediately visible underneath the departing copy.
        if (!checkingAccount) ReadAccount();
    }

    private void PresentStatus()
    {
        if (menu.IsVisible) menu.RenderStatus(account, checkingAccount);
    }

    private void ShowMenu(bool pin)
    {
        pinned = pin;
        outside = double.PositiveInfinity;
        if (!menu.IsVisible)
        {
            menu.ReturnToStatus();
            menu.RenderStatus(account, checkingAccount);
            menu.Opacity = 0;
            nint menuHandle = new WindowInteropHelper(menu).EnsureHandle();
            var dpi = VisualTreeHelper.GetDpi(this);
            PositionMenuAt(menuHandle, new Size(menu.Width * dpi.DpiScaleX, menu.Height * dpi.DpiScaleY));
            menu.Show();
            menu.UpdateLayout();
            PositionMenu();
            menu.Opacity = settings.MenuOpacity;
            return;
        }
        PositionMenu();
    }

    private void HideMenu()
    {
        if (!menu.IsVisible) return;
        pinned = false;
        suppressHover = art.IsMouseOver;
        menu.Hide();
        menu.ReturnToStatus();
    }

    private void ChangeSettings(bool updateStatus)
    {
        double previousInset = BodyInset(PetDeviceSize());
        if (ApplySize())
        {
            edgeRebound = null;
            ClampPosition(WindowOrigin() + new Vector(previousInset - BodyInset(PetDeviceSize()), 0));
        }
        menu.Opacity = settings.MenuOpacity;
        if (updateStatus) PresentStatus();
        PositionMenu();
        ScheduleSave();
    }

    private bool ApplySize()
    {
        double width = DragonArt.ArtWidth * .82 * settings.Scale + 14;
        double height = DragonArt.ArtHeight * .82 * settings.Scale + 14;
        if (artView.Width == width - 14 && artView.Height == height - 14) return false;
        EndReboundStage();
        artView.Width = width - 14;
        artView.Height = height - 14;
        Width = width;
        Height = height;
        refreshSurfaceScale = true;
        return true;
    }

    private void PlaceInitially()
    {
        Drawing.Rectangle work = NativeMethods.WorkArea(0, 0);
        var dimensions = PetDeviceSize();
        double dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var horizontal = ArtworkOffsets(dimensions, dpiScale);
        var position = new Point(work.Right - horizontal.Right - 24, work.Bottom - dimensions.Height - 22);
        if (settings.X is int x && settings.Y is int y)
        {
            var savedOrigin = new Point(x - BodyInset(dimensions), y);
            var center = savedOrigin + new Vector((horizontal.Left + horizontal.Right) / 2, dimensions.Height / 2);
            if (WorkArea(center).Contains((int)center.X, (int)center.Y)) position = savedOrigin;
        }
        ClampPosition(position);
    }

    private void PositionMenu(bool deferMonitorChange = false)
    {
        if (!menu.IsVisible || menu.IsMouseCaptureWithin) return;
        nint menuHandle = new WindowInteropHelper(menu).Handle;
        PositionMenuAt(menuHandle, NativeMethods.WindowSize(menuHandle) ?? DeviceSize(menu), deferMonitorChange);
    }

    private void QueueMenuPosition()
    {
        if (menuPlacementQueued || !menu.IsVisible || lifetime.IsCancellationRequested) return;
        menuPlacementQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            menuPlacementQueued = false;
            if (!lifetime.IsCancellationRequested) PositionMenu();
        });
    }

    private void PositionMenuAt(nint menuHandle, Size menuSize, bool deferMonitorChange = false)
    {
        Point start = WindowOrigin();
        var petSize = reboundStage?.WindowSize ?? NativeMethods.WindowSize(handle) ?? PetDeviceSize();
        Point location = GetMenuSurfacePosition(start, petSize, menuSize);
        Point rounded = new(Math.Round(location.X), Math.Round(location.Y));
        var menuBounds = NativeMethods.WindowBounds(menuHandle);
        if (menuBounds is { } current && current.Left == rounded.X && current.Top == rounded.Y) return;
        bool sameMonitor = NativeMethods.StaysOnCurrentMonitor(menuHandle, (int)rounded.X, (int)rounded.Y);
        if (deferMonitorChange && !sameMonitor) QueueMenuPosition();
        else Move(menuHandle, rounded, sameMonitor);
    }

    private Point GetMenuSurfacePosition(Point start, Size petSize, Size menuSize)
    {
        var horizontal = ArtworkOffsets(petSize, VisualTreeHelper.GetDpi(this).DpiScaleX);
        start.X += horizontal.Left;
        petSize.Width = horizontal.Right - horizontal.Left;
        var work = WorkArea(start + new Vector(petSize.Width / 2, petSize.Height / 2));
        Point placement = GetMenuPosition(start, petSize, menuSize, menuSize.Height, work);
        var heights = menu.ViewHeights;
        double scale = menuSize.Height / menu.Height;
        double from = GetMenuPosition(start, petSize, new Size(menuSize.Width, heights.From * scale), menuSize.Height, work).Y;
        double to = heights.To == heights.From ? from :
            GetMenuPosition(start, petSize, new Size(menuSize.Width, heights.To * scale), menuSize.Height, work).Y;
        menu.SetViewOffsets((from - placement.Y) / scale, (to - placement.Y) / scale);
        return placement;
    }

    private static Point GetMenuPosition(Point start, Size petSize, Size menuSize, double reservedHeight, Drawing.Rectangle work)
    {
        const int gap = 3;
        double left = start.X - menuSize.Width - gap;
        if (left < work.Left) left = start.X + petSize.Width + gap;
        if (left + menuSize.Width > work.Right)
        {
            left = start.X + (petSize.Width - menuSize.Width) / 2;
            double top = start.Y - reservedHeight - gap >= work.Top ? start.Y - menuSize.Height - gap :
                start.Y + petSize.Height + gap;
            return Inside(new Point(left, top), menuSize, work);
        }
        return Inside(new Point(left, start.Y + (petSize.Height - menuSize.Height) / 2), menuSize, work);
    }

    private void BeginPress(object sender, MouseButtonEventArgs e)
    {
        double now = clock.Elapsed.TotalSeconds;
        bool caught = IsRebounding(now);
        settleAfterPress = edgeRebound is not null;
        edgeRebound = null;
        Point artPoint = e.GetPosition(art);
        pressed = art.PointToScreen(artPoint);
        EndReboundStage();
        dragExpression.Press(pressed.Value, now, caught);
        queuedCursor = pressed.Value;
        anchor = WindowOrigin();
        lastMouseDragSample = 0;
        lastDragPosition = null;
        pressRegion = art.Region(artPoint);
        art.CaptureMouse();
        e.Handled = true;
    }

    private void SampleMouseDrag(object sender, MouseEventArgs args)
    {
        if (pressed is null) return;
        long now = Stopwatch.GetTimestamp();
        if (now - lastMouseDragSample < Stopwatch.Frequency / 180) return;
        lastMouseDragSample = now;
        if (NativeMethods.GetCursorPos(out var cursor)) TrackDrag(new Point(cursor.X, cursor.Y));
    }

    private void TrackDrag(Point cursor)
    {
        SampleDragExpression(cursor);
        queuedCursor = cursor;
        if (!motionQueued) MoveDrag(cursor, deferMonitorChange: true);
    }

    private void SampleDragExpression(Point cursor)
    {
        if (pressed is Point origin)
            dragExpression.Move(cursor, clock.Elapsed.TotalSeconds, VisualTreeHelper.GetDpi(this).DpiScaleX,
                dragging || (cursor - origin).LengthSquared >= 36);
    }

    private void QueueMotion()
    {
        if (motionQueued) return;
        motionQueued = true;
        // Crossing a DPI boundary can synchronously resize the HWND and its WPF render target.
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            try
            {
                if (lifetime.IsCancellationRequested) return;
                if (pressed is not null) MoveDrag(queuedCursor);
                else AdvanceRebound(clock.Elapsed.TotalSeconds);
            }
            finally
            {
                motionQueued = false;
            }
        });
    }

    private void MoveDrag(Point cursor, bool deferMonitorChange = false)
    {
        if (pressed is not Point origin) return;
        Vector delta = cursor - origin;
        if (!dragging && delta.Length < 6) return;
        if (!dragging)
        {
            if (menu.IsVisible) pinned = true;
            save.Stop();
        }
        dragging = true;
        Point destination = RoundPoint(anchor + delta);
        if (lastDragPosition == destination) return;
        int revision = dpiRevision;
        if (!TryMoveMotion(destination, deferMonitorChange)) return;
        lastDragPosition = destination;
        if (revision != dpiRevision)
        {
            // WPF may reposition the window with the new monitor's suggested rectangle.
            Point actual = WindowOrigin();
            anchor += actual - destination;
            lastDragPosition = actual;
        }
        PositionMenu(deferMonitorChange);
    }

    private bool TryMoveMotion(Point destination, bool deferMonitorChange)
    {
        bool sameMonitor = NativeMethods.StaysOnCurrentMonitor(handle, (int)destination.X, (int)destination.Y);
        if (deferMonitorChange && !sameMonitor)
        {
            QueueMotion();
            return false;
        }
        Move(handle, destination, sameMonitor);
        return true;
    }

    private void RecoverDragCapture()
    {
        if (pressed is null || art.IsMouseCaptured || lifetime.IsCancellationRequested) return;
        if (NativeMethods.IsLeftButtonDown() && art.CaptureMouse()) return;
        pressed = null;
        dragExpression.Release(clock.Elapsed.TotalSeconds);
        FinishDrag();
    }

    private void EndPress(object sender, MouseButtonEventArgs e)
    {
        if (pressed is null) return;
        if (NativeMethods.GetCursorPos(out var cursor))
        {
            var point = new Point(cursor.X, cursor.Y);
            SampleDragExpression(point);
            MoveDrag(point);
        }
        pressed = null;
        art.ReleaseMouseCapture();
        double now = clock.Elapsed.TotalSeconds;
        dragExpression.Release(now);
        art.SetDragFace(dragExpression.At(now, false), now, dragExpression.DizzyUntil);
        if (!dragging)
        {
            if (art.Trigger(pressRegion, now) && pressRegion == Reaction.Brooch && art.TakePendantLaunch() is { } launch)
            {
                Point origin = art.PointToScreen(new Point());
                Vector x = (art.PointToScreen(new Point(100, 0)) - origin) / 100;
                Vector y = (art.PointToScreen(new Point(0, 100)) - origin) / 100;
                var toScreen = new Matrix(x.X, x.Y, y.X, y.Y, origin.X, origin.Y);
                var placement = launch.Placement;
                placement.Append(toScreen);
                fallingPendant = new FallingPendant(launch with { Placement = placement }, now);
                pendantGaze = fallingPendant.Gaze;
            }
        }
        FinishDrag();
        e.Handled = true;
    }

    private bool IsRebounding(double now) => edgeRebound is { } recoil && now - reboundStarted < recoil.SettlingTime;

    private void FinishDrag()
    {
        if (!dragging && !settleAfterPress) return;
        dragging = false;
        settleAfterPress = false;
        Point released = WindowOrigin();
        var size = PetDeviceSize();
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        reboundStarted = entered = clock.Elapsed.TotalSeconds;
        edgeRebound = EdgeRebound.Start(released, ActiveLimits(released, size, dpi), dpi);
        if (edgeRebound is { } recoil)
        {
            BeginReboundStage(recoil, released);
            reboundStarted = clock.Elapsed.TotalSeconds;
        }
        else
        {
            PositionMenu();
            ScheduleSave();
        }
    }

    private void AdvanceRebound(double now, bool deferMonitorChange = false)
    {
        if (pressed is not null || edgeRebound is not { } recoil) return;
        double elapsed = now - reboundStarted;
        Point destination = recoil.PositionAt(elapsed);
        if (reboundStage is { } stage)
        {
            SetReboundPosition(stage, destination);
            if (elapsed >= recoil.Duration)
            {
                edgeRebound = null;
                EndReboundStage();
                ScheduleSave();
            }
            PositionMenu(deferMonitorChange);
            return;
        }
        destination = RoundPoint(destination);
        if (destination != WindowOrigin())
        {
            if (!TryMoveMotion(destination, deferMonitorChange)) return;
            PositionMenu(deferMonitorChange);
        }
        if (elapsed < recoil.Duration) return;
        edgeRebound = null;
        ScheduleSave();
    }

    private void BeginReboundStage(EdgeRebound recoil, Point released)
    {
        Size windowSize = NativeMethods.WindowSize(handle) ?? PetDeviceSize();
        Rect travel = recoil.TravelBounds;
        var origin = new Point(Math.Floor(travel.Left), Math.Floor(travel.Top));
        var surfaceSize = new Size(Math.Ceiling(travel.Right) - origin.X + windowSize.Width,
            Math.Ceiling(travel.Bottom) - origin.Y + windowSize.Height);
        // Move the character inside one surface on a single monitor. Native movement still
        // handles transitions between monitors so WPF receives its normal DPI notifications.
        if (!NativeMethods.IsOnWindowMonitor(handle, new Rect(travel.BottomRight, windowSize)) ||
            !NativeMethods.IsOnWindowMonitor(handle, new Rect(travel.TopRight, windowSize)) ||
            !NativeMethods.IsOnWindowMonitor(handle, new Rect(travel.BottomLeft, windowSize)) ||
            !NativeMethods.IsOnWindowMonitor(handle, new Rect(origin, windowSize)) ||
            !NativeMethods.IsOnWindowMonitor(handle, new Rect(origin, surfaceSize))) return;
        var stage = new ReboundStage(origin, windowSize, VisualTreeHelper.GetDpi(this), released);
        reboundStage = stage;
        SetReboundPosition(stage, released);
        if (!PlaceReboundFrame(origin, surfaceSize, released, stage.Dpi)) EndReboundStage();
    }

    private void SetReboundPosition(ReboundStage stage, Point position)
    {
        stage.Position = position;
        reboundOffset.X = (position.X - stage.Origin.X) / stage.Dpi.DpiScaleX;
        reboundOffset.Y = (position.Y - stage.Origin.Y) / stage.Dpi.DpiScaleY;
    }

    private void EndReboundStage()
    {
        if (reboundStage is not { } stage) return;
        reboundStage = null;
        reboundOffset.X = reboundOffset.Y = 0;
        Point destination = RoundPoint(stage.Position);
        if (!PlaceReboundFrame(destination, stage.WindowSize, destination, stage.Dpi))
            NativeMethods.PlaceWindow(handle, destination, stage.WindowSize);
    }

    private bool PlaceReboundFrame(Point origin, Size size, Point position, DpiScale dpi)
    {
        // Publish the current artwork together with the new native bounds. Moving first would
        // let the compositor display the previous transparent buffer at the new position.
        var visual = new DrawingVisual();
        double scale = Math.Min(artView.Width / DragonArt.ArtWidth, artView.Height / DragonArt.ArtHeight);
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new MatrixTransform(scale, 0, 0, scale,
                7 + (position.X - origin.X) / dpi.DpiScaleX, 7 + (position.Y - origin.Y) / dpi.DpiScaleY));
            context.DrawDrawing(art.CurrentDrawing);
            context.Pop();
        }
        var frame = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        frame.Render(visual);
        return LayeredFrame.Present(handle, origin, frame);
    }

    private void ScheduleSave()
    {
        save.Stop();
        save.Start();
    }

    private void SettingsSaved()
    {
        if (handle != 0)
        {
            var location = edgeRebound is { } recoil ? recoil.PositionAt(recoil.Duration) : WindowOrigin();
            settings.X = (int)Math.Round(location.X + BodyInset(PetDeviceSize()));
            settings.Y = (int)location.Y;
        }
        menu.ReportSave(settings.Save());
    }

    private Point WindowOrigin() => reboundStage?.Position ?? (NativeMethods.WindowBounds(handle) is { } bounds
        ? new Point(bounds.Left, bounds.Top) : PointToScreen(new Point()));

    private void ClampPosition(Point start)
    {
        var size = PetDeviceSize();
        double dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Move(handle, ClampToLimits(start, ActiveLimits(start, size, dpiScale)));
    }

    private static Rect ActiveLimits(Point start, Size size, double dpiScale)
    {
        var horizontal = ArtworkOffsets(size, dpiScale);
        var work = WorkArea(start + new Vector((horizontal.Left + horizontal.Right) / 2, size.Height / 2));
        return PetOriginLimits(size, dpiScale, work);
    }

    internal static Point ClampPetOrigin(Point start, Size window, double dpiScale, Drawing.Rectangle work) =>
        ClampToLimits(start, PetOriginLimits(window, dpiScale, work));

    internal static Rect PetOriginLimits(Size window, double dpiScale, Drawing.Rectangle work)
    {
        // The transparent canvas extends past the resting artwork so spread wings still have room to render.
        var horizontal = ArtworkOffsets(window, dpiScale);
        double margin = 3 * dpiScale;
        double minimumX = work.Left + margin - horizontal.Left;
        double maximumX = work.Right - margin - horizontal.Right;
        if (minimumX > maximumX) minimumX = maximumX = (minimumX + maximumX) / 2;
        return new Rect(new Point(minimumX, work.Top), new Point(maximumX, Math.Max(work.Top, work.Bottom - window.Height)));
    }

    private static Point ClampToLimits(Point point, Rect limits) =>
        new(Math.Clamp(point.X, limits.Left, limits.Right), Math.Clamp(point.Y, limits.Top, limits.Bottom));

    internal static (double Left, double Right) ArtworkOffsets(Size window, double dpiScale)
    {
        var bounds = DragonArt.RestingHorizontalBounds;
        double padding = 7 * dpiScale;
        double scale = (window.Width - 2 * padding) / DragonArt.ArtWidth;
        return (padding + bounds.Left * scale, padding + bounds.Right * scale);
    }

    private static Size DeviceSize(Window window)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        return new Size(window.Width * dpi.DpiScaleX,
            (double.IsNaN(window.Height) ? window.ActualHeight : window.Height) * dpi.DpiScaleY);
    }

    private Size PetDeviceSize()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Size((artView.Width + 14) * dpi.DpiScaleX, (artView.Height + 14) * dpi.DpiScaleY);
    }

    private double BodyInset(Size stage) => (stage.Width - 14 * VisualTreeHelper.GetDpi(this).DpiScaleX) *
        (DragonArt.ArtWidth - DragonArt.BodyWidth) / (2 * DragonArt.ArtWidth);

    private static Drawing.Rectangle WorkArea(Point p) => NativeMethods.WorkArea((int)p.X, (int)p.Y);

    private static Point Inside(Point point, Size size, Drawing.Rectangle work) =>
        new(Math.Clamp(point.X, work.Left, Math.Max(work.Left, work.Right - size.Width)),
            Math.Clamp(point.Y, work.Top, Math.Max(work.Top, work.Bottom - size.Height)));

    private static void Move(nint window, Point point, bool? sameMonitor = null) =>
        NativeMethods.MoveWindow(window, (int)Math.Round(point.X), (int)Math.Round(point.Y), sameMonitor);

    private static Point RoundPoint(Point point) => new(Math.Round(point.X), Math.Round(point.Y));
}
