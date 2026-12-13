using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Drawing = System.Drawing;

namespace DragonPet;

internal sealed class PetWindow : Window
{
    public const string DisplayName = "GPT";
    private readonly DragonArt art = new();
    private readonly FarewellDissolve farewell = new();
    private readonly Viewbox artView;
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
    private bool dragging, checkingAccount, exiting;
    private double farewellStartAt = double.PositiveInfinity;
    private Point? lastDragPosition;
    private Point queuedCursor;
    private bool motionQueued, menuPlacementQueued;
    private int dpiRevision;
    private long lastMouseDragSample;
    private enum ReboundStage { None, Preparing, WaitingPresent, Gliding }

    private readonly DragExpression dragExpression = new();
    private EdgeRebound? edgeRebound;
    private Drawing.Rectangle reboundWorkArea;
    private ReboundStage reboundStage;
    private double reboundStarted;
    private bool settleAfterPress;
    private readonly ManualResetEventSlim reboundGlideSignal = new(false);
    private Thread? reboundVSyncThread;
    private int reboundTickPending;
    private double artPausedTotal;
    private double artPauseStarted = double.NaN;
    private double nextAccount, nextRender;
    private TimeSpan? lastFrame, lastRenderingSignal;
    private readonly FramePacer framePacer = new();
    private bool refreshSurfaceScale = true;

    public PetWindow(PetSettings settings)
    {
        this.settings = settings;
        art.HeadFollowsCursor = settings.HeadFollowsCursor;
        Title = DisplayName;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        var stage = new Grid { Width = DragonArt.ArtWidth, Height = DragonArt.ArtHeight, Children = { art, farewell } };
        artView = new Viewbox { Child = stage, Stretch = Stretch.Uniform, Margin = new Thickness(7) };
        Content = new Canvas { Children = { artView } };
        ApplySize();

        menu = new PetMenu(settings, ChangeSettings, HideMenu, Refresh, BeginExit);
        menu.PlacementChanged += QueueMenuPosition;
        menu.SizeChanged += (_, _) => QueueMenuPosition();
        menu.DpiChanged += (_, _) => QueueMenuPosition();
        menu.AddHandler(Mouse.LostMouseCaptureEvent, new MouseEventHandler((_, _) => QueueMenuPosition()), true);
        DpiChanged += (_, _) =>
        {
            dpiRevision++;
            refreshSurfaceScale = true;
            if (pressed is null && edgeRebound is not null)
            {
                StopRebound();
                ClampPosition(WindowOrigin());
                ScheduleSave();
            }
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
            StartStartupAppear();
            menuTimer.Start();
            CompositionTarget.Rendering += RenderFrame;
        };
        Closing += (_, _) => SettingsSaved();
        Closed += (_, _) =>
        {
            menuTimer.Stop();
            save.Stop();
            CompositionTarget.Rendering -= RenderFrame;
            StopRebound();
            lifetime.Cancel();
            reboundGlideSignal.Set();
            fallingCard?.Close();
            fallingCard = null;
            fallingPendant?.Close();
            fallingPendant = null;
        };
        menuTimer.Tick += Tick;
        save.Tick += (_, _) => { save.Stop(); SettingsSaved(); };
        art.MouseEnter += (_, _) =>
        {
            if (!exiting && pressed is null && edgeRebound is null) art.Trigger(Reaction.Notice);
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
            if (!exiting)
            {
                if (menu.IsOpenOrOpening) HideMenu();
                else ShowMenu();
            }
            e.Handled = true;
        };
        DisplaySettingsChangedHandler = (_, _) =>
            Dispatcher.BeginInvoke(() =>
            {
                if (handle == 0 || lifetime.IsCancellationRequested) return;
                if (pressed is null)
                {
                    bool wasRebounding = edgeRebound is not null;
                    StopRebound();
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

    private double ArtTime(double wallNow) =>
        double.IsNaN(artPauseStarted) ? wallNow - artPausedTotal : artPauseStarted - artPausedTotal;

    private void PauseArtClock(double wallNow)
    {
        if (double.IsNaN(artPauseStarted)) artPauseStarted = wallNow;
    }

    private void ResumeArtClock(double wallNow)
    {
        if (double.IsNaN(artPauseStarted)) return;
        artPausedTotal += Math.Max(0, wallNow - artPauseStarted);
        artPauseStarted = double.NaN;
        lastFrame = null;
    }

    private void StopRebound()
    {
        edgeRebound = null;
        reboundStage = ReboundStage.None;
        reboundGlideSignal.Reset();
        ResumeArtClock(clock.Elapsed.TotalSeconds);
    }

    private void StartReboundVSync()
    {
        if (reboundVSyncThread is null && !lifetime.IsCancellationRequested)
        {
            reboundVSyncThread = new Thread(RunReboundVSyncLoop)
            {
                IsBackground = true,
                Name = "DragonPet.ReboundVSync"
            };
            reboundVSyncThread.Start();
        }
        reboundGlideSignal.Set();
    }

    private void RunReboundVSyncLoop()
    {
        var token = lifetime.Token;
        while (!token.IsCancellationRequested)
        {
            try { reboundGlideSignal.Wait(token); }
            catch (OperationCanceledException) { break; }
            if (token.IsCancellationRequested) break;

            long before = Stopwatch.GetTimestamp();
            int hr = NativeMethods.DwmFlush();
            double elapsedMs = (Stopwatch.GetTimestamp() - before) * 1000.0 / Stopwatch.Frequency;
            if (hr != 0 || elapsedMs < 1.0) Thread.Sleep(4);

            if (!reboundGlideSignal.IsSet || token.IsCancellationRequested) continue;
            if (Interlocked.Exchange(ref reboundTickPending, 1) != 0) continue;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
            {
                try
                {
                    if (lifetime.IsCancellationRequested) return;
                    if (reboundStage == ReboundStage.Gliding && pressed is null && !motionQueued)
                    {
                        double now = clock.Elapsed.TotalSeconds;
                        AdvanceRebound(now, deferMonitorChange: true);
                        // Keep independent companion windows (falling pendant/card, menu) smooth at VSync rate.
                        if (reboundStage == ReboundStage.Gliding) AdvanceCompanionWindows(now);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref reboundTickPending, 0);
                }
            });
        }
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs rendering || rendering.RenderingTime == lastRenderingSignal) return;
        TimeSpan current = rendering.RenderingTime;
        lastRenderingSignal = current;
        double now = clock.Elapsed.TotalSeconds;
        bool hasCursor = NativeMethods.GetCursorPos(out var cursor);
        var screenPoint = new Point(cursor.X, cursor.Y);

        if (pressed is null && edgeRebound is not null)
        {
            // Keep PetWindow's visual tree clean during the brief rebound flight so WPF's async render
            // thread never calls UpdateLayeredWindowEx with a stale position over SWP_NOSENDCHANGING.
            if (reboundStage == ReboundStage.Preparing)
            {
                reboundStage = ReboundStage.WaitingPresent;
                AdvanceArtwork(now, current, hasCursor, screenPoint, immediateReboundFace: true);
                PauseArtClock(now);
                return;
            }
            if (reboundStage == ReboundStage.WaitingPresent)
            {
                // CompositionTarget.Rendering only fires again after the Preparing frame has finished presenting.
                reboundStage = ReboundStage.Gliding;
                reboundStarted = now;
                AdvanceCompanionWindows(now);
                StartReboundVSync();
                return;
            }
            // While gliding, DwmFlush drives smooth full-refresh window motion; still advance separate windows.
            AdvanceCompanionWindows(now);
            return;
        }

        bool draw = framePacer.ShouldRender(current, settings.FrameRate);
        if (!draw && pressed is null) return;
        // Mouse capture and window motion follow the compositor even when an artwork frame is skipped.
        if (hasCursor && pressed is not null) TrackDrag(screenPoint);
        if (!draw) return;
        AdvanceArtwork(now, current, hasCursor, screenPoint, immediateReboundFace: false);
    }

    private void AdvanceArtwork(double wallNow, TimeSpan current, bool hasCursor, Point screenPoint, bool immediateReboundFace)
    {
        double delta = lastFrame is TimeSpan previous ? Math.Clamp((current - previous).TotalSeconds, 0, .1) : 1.0 / 60;
        lastFrame = current;
        if (refreshSurfaceScale)
        {
            refreshSurfaceScale = false;
            art.SetDisplayScale(.82 * settings.Scale * VisualTreeHelper.GetDpi(this).DpiScaleX);
        }
        Point? pointer = hasCursor && !(farewell.IsActive && !farewell.IsAppear) ? art.PointFromScreen(screenPoint) : null;
        AdvanceFallingPendant(wallNow);
        if (exiting && !(farewell.IsActive && !farewell.IsAppear) && wallNow >= farewellStartAt)
            StartFarewellDissolve();
        double artNow = ArtTime(wallNow);
        if (farewell.IsActive)
        {
            farewell.Advance(delta);
            if (farewell.IsActive)
                art.SetFarewell(farewell.CurrentSmile, farewell.CurrentHeadTilt, farewell.CurrentCutY);
            else
                art.SetFarewell(0, 0, null);
        }
        bool suppressDragFace = farewell.IsActive && !farewell.IsAppear;
        art.SetDragFace(suppressDragFace ? DragFace.None : dragExpression.At(artNow, IsRebounding(wallNow)),
            artNow, dragExpression.DizzyUntil, immediateReboundFace);
        art.Advance(artNow, delta, pointer, pointerWind: !farewell.IsActive && !exiting && pressed is null && edgeRebound is null,
            pendantTarget: !suppressDragFace && pendantGaze is Point target ? art.PointFromScreen(target) : null,
            allowIdle: !menu.HasMessageDraft && !menu.IsTransitioning && !menu.IsQuotaPreviewActive);
        if (art.TakeBonkInterruption()) dragExpression.Interrupt(artNow);
        if (art.PendantAvailable) pendantGaze = null;
        menu.SetSpeech(art.Speech);
        if (art.FringeImpulse != 0) menu.OnBreeze(art.FringeImpulse);
        AdvanceMenuAndCard(wallNow);
        if (exiting && farewell.IsFinished && !menu.IsVisible) Close();
    }

    private void AdvanceFallingPendant(double wallNow)
    {
        if (fallingPendant is not { } pendant) return;
        bool exited = pendant.Advance(wallNow);
        pendantGaze = pendant.Gaze;
        if (!exited) return;
        fallingPendant = null;
        pendant.Close();
        art.PendantLeftScreen(ArtTime(wallNow));
    }

    private void AdvanceCompanionWindows(double now)
    {
        AdvanceFallingPendant(now);
        AdvanceMenuAndCard(now);
    }

    private void AdvanceMenuAndCard(double now)
    {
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
        if (exiting || !menu.IsVisible || menu.IsClosing) return;
        double now = clock.Elapsed.TotalSeconds;
        if ((settings.ShowQuota || settings.ShowReset) && !menu.IsQuotaPreviewActive && !checkingAccount && now >= nextAccount)
            ReadAccount();
        if (!dragging && edgeRebound is null && now >= nextRender)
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

    private void ShowMenu()
    {
        if (exiting) return;
        if (!menu.IsVisible)
        {
            menu.ReturnToStatus();
            menu.RenderStatus(account, checkingAccount);
            menu.Opacity = 0;
            nint menuHandle = new WindowInteropHelper(menu).EnsureHandle();
            var dpi = VisualTreeHelper.GetDpi(this);
            PositionMenuAt(menuHandle, new Size(menu.Width * dpi.DpiScaleX, menu.Height * dpi.DpiScaleY));
            menu.BeginOpenAnimation();
            menu.Show();
            menu.UpdateLayout();
            PositionMenu();
            menu.Opacity = settings.MenuOpacity;
            return;
        }
        if (menu.IsClosing) menu.BeginOpenAnimation();
        PositionMenu();
    }

    private void HideMenu()
    {
        if (!menu.IsVisible) return;
        menu.BeginCloseAnimation();
    }

    private void BeginExit()
    {
        if (exiting) return;
        exiting = true;
        pressed = null;
        dragging = false;
        settleAfterPress = false;
        if (art.IsMouseCaptured) art.ReleaseMouseCapture();
        StopRebound();
        fallingCard?.Close();
        fallingCard = null;
        if (menu.IsVisible)
        {
            menu.BeginCloseAnimation();
            farewellStartAt = clock.Elapsed.TotalSeconds + .35;
        }
        else
        {
            StartFarewellDissolve();
        }
    }

    private void StartStartupAppear()
    {
        if (lifetime.IsCancellationRequested || exiting) return;
        refreshSurfaceScale = false;
        art.SetDisplayScale(.82 * settings.Scale * VisualTreeHelper.GetDpi(this).DpiScaleX);
        art.Advance(0, 1.0 / 60, null, pointerWind: false, pendantTarget: null);
        farewell.StartAppear(art);
        art.SetFarewell(0, 0, farewell.CurrentCutY);
    }

    private void StartFarewellDissolve()
    {
        if (lifetime.IsCancellationRequested || (farewell.IsActive && !farewell.IsAppear)) return;
        art.IsHitTestVisible = false;
        farewell.Start(art);
        art.SetFarewell(farewell.CurrentSmile, farewell.CurrentHeadTilt, farewell.CurrentCutY);
    }

    private void ChangeSettings(bool updateStatus)
    {
        double previousInset = BodyInset(PetDeviceSize());
        if (ApplySize())
        {
            StopRebound();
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
        var petSize = NativeMethods.WindowSize(handle) ?? PetDeviceSize();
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
        // Use the same monitor as the spring, including when the artwork's center overhangs it.
        var work = edgeRebound is not null ? reboundWorkArea : NativeMethods.WorkArea(new Rect(start, petSize));
        var horizontal = ArtworkOffsets(petSize, VisualTreeHelper.GetDpi(this).DpiScaleX);
        start.X += horizontal.Left;
        petSize.Width = horizontal.Right - horizontal.Left;
        var heights = menu.ViewHeights;
        double scale = menuSize.Height / menu.Height;
        Point from = GetMenuPosition(start, petSize, new Size(menuSize.Width, heights.From * scale), menuSize.Height, work);
        if (!menu.IsTransitioning)
        {
            // Move the composed panel as a single image. Changing its WPF transform as the HWND
            // moves lets the compositor briefly show a frame with the previous offset.
            return new Point(from.X, from.Y - menu.ViewOffset * scale);
        }

        Point placement = GetMenuPosition(start, petSize, menuSize, menuSize.Height, work);
        double to = heights.To == heights.From ? from.Y :
            GetMenuPosition(start, petSize, new Size(menuSize.Width, heights.To * scale), menuSize.Height, work).Y;
        menu.SetViewOffsets((from.Y - placement.Y) / scale, (to - placement.Y) / scale);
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
        if (exiting) return;
        double wallNow = clock.Elapsed.TotalSeconds;
        bool caught = IsRebounding(wallNow);
        settleAfterPress = edgeRebound is not null;
        StopRebound();
        if (settleAfterPress) art.InvalidateVisual();
        Point artPoint = e.GetPosition(art);
        pressed = art.PointToScreen(artPoint);
        dragExpression.Press(pressed.Value, ArtTime(wallNow), caught);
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
            dragExpression.Move(cursor, ArtTime(clock.Elapsed.TotalSeconds), VisualTreeHelper.GetDpi(this).DpiScaleX,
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
        if (!dragging) save.Stop();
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
        dragExpression.Release(ArtTime(clock.Elapsed.TotalSeconds));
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
        double wallNow = clock.Elapsed.TotalSeconds;
        double artNow = ArtTime(wallNow);
        dragExpression.Release(artNow);
        if (!dragging)
        {
            if (art.Trigger(pressRegion, artNow))
            {
                if (pressRegion == Reaction.Head)
                {
                    settings.HeadFollowsCursor = !settings.HeadFollowsCursor;
                    art.HeadFollowsCursor = settings.HeadFollowsCursor;
                    menu.OnFollowModeChanged(settings.HeadFollowsCursor);
                    ScheduleSave();
                }
                else if (pressRegion == Reaction.Brooch && art.TakePendantLaunch() is { } launch)
                {
                    Point origin = art.PointToScreen(new Point());
                    Vector x = (art.PointToScreen(new Point(100, 0)) - origin) / 100;
                    Vector y = (art.PointToScreen(new Point(0, 100)) - origin) / 100;
                    var toScreen = new Matrix(x.X, x.Y, y.X, y.Y, origin.X, origin.Y);
                    var placement = launch.Placement;
                    placement.Append(toScreen);
                    fallingPendant = new FallingPendant(launch with { Placement = placement }, wallNow);
                    pendantGaze = fallingPendant.Gaze;
                }
            }
        }
        FinishDrag();
        art.SetDragFace(dragExpression.At(artNow, IsRebounding(wallNow)), artNow, dragExpression.DizzyUntil);
        e.Handled = true;
    }

    private bool IsRebounding(double now) => edgeRebound is { } recoil &&
        (double.IsNaN(reboundStarted) || now - reboundStarted < recoil.SettlingTime);

    private void FinishDrag()
    {
        if (!dragging && !settleAfterPress) return;
        dragging = false;
        settleAfterPress = false;
        Point released = WindowOrigin();
        var size = PetDeviceSize();
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double now = clock.Elapsed.TotalSeconds;
        reboundWorkArea = NativeMethods.WorkArea(new Rect(released, size));
        edgeRebound = EdgeRebound.Start(released, PetOriginLimits(size, dpi, reboundWorkArea), dpi);
        reboundStarted = edgeRebound is null ? now : double.NaN;
        reboundStage = edgeRebound is null ? ReboundStage.None : ReboundStage.Preparing;
        if (edgeRebound is null)
        {
            PositionMenu();
            ScheduleSave();
        }
    }

    private void AdvanceRebound(double now, bool deferMonitorChange = false)
    {
        if (pressed is not null || edgeRebound is not { } recoil) return;
        if (double.IsNaN(reboundStarted)) reboundStarted = now;
        double elapsed = now - reboundStarted;
        Point destination = RoundPoint(recoil.PositionAt(elapsed));
        if (destination != WindowOrigin())
        {
            if (!TryMoveMotion(destination, deferMonitorChange)) return;
            if (edgeRebound is null) return;
            PositionMenu(deferMonitorChange);
        }
        if (elapsed < recoil.Duration) return;
        StopRebound();
        ScheduleSave();
        // Immediately resume artwork animation on landing so WPF re-locks to DWM VSync without delay.
        bool hasCursor = NativeMethods.GetCursorPos(out var cursor);
        var screenPoint = new Point(cursor.X, cursor.Y);
        AdvanceArtwork(now, lastFrame is TimeSpan prev ? prev + TimeSpan.FromMilliseconds(4) : TimeSpan.FromSeconds(now),
            hasCursor, screenPoint, immediateReboundFace: false);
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

    private Point WindowOrigin() => NativeMethods.WindowBounds(handle) is { } bounds
        ? new Point(bounds.Left, bounds.Top) : PointToScreen(new Point());

    private void ClampPosition(Point start)
    {
        var size = PetDeviceSize();
        double dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Move(handle, ClampToLimits(start, ActiveLimits(start, size, dpiScale)));
    }

    private static Rect ActiveLimits(Point start, Size size, double dpiScale) =>
        PetOriginLimits(size, dpiScale, NativeMethods.WorkArea(new Rect(start, size)));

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
