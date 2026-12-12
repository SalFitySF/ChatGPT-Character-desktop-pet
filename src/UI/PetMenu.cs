using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DragonPet;

internal sealed class PetMenu : Window
{
    private static readonly Brush Surface = DragonArt.Color("#211B2B");
    private static readonly Brush Line = DragonArt.Color("#463650");
    private static readonly Brush Card = DragonArt.Color("#2C2239");
    private static readonly Brush ButtonHover = DragonArt.Color("#433352");
    private static readonly Brush White = DragonArt.Color("#F8F2FF");
    private static readonly Brush Muted = DragonArt.Color("#BFB0CE");
    private static readonly Brush Violet = DragonArt.Color("#D6B7FF");
    private readonly PetSettings preferences;
    private readonly StackPanel body = new();
    private readonly ScrollViewer viewport;
    private readonly Grid panelRoot;
    private readonly MenuStarlightOverlay starlight = new();
    private readonly ScaleTransform shellScale = new(1, 1);
    private readonly TranslateTransform viewOffset = new();
    private readonly Stopwatch viewClock = new();
    private readonly Stopwatch revealClock = new();
    private readonly LinearGradientBrush revealMask;
    private readonly GradientStop revealStop0, revealStop1;
    private enum RevealState { Hidden, Opening, Open, Closing }
    private RevealState revealState = RevealState.Hidden;
    private double lastRevealElapsed;
    private Action? pendingCloseCallback;
    private const double RevealSweepDuration = .40, CloseSweepDuration = .38, SweepFeather = .085;
    private readonly StackPanel status = new();
    private readonly StackPanel settingsView = new();
    private readonly TextBlock title = Text(PetWindow.DisplayName, 21, White, true);
    private readonly TextBlock saveError = Text("保存失败，请检查设置目录的写入权限。", 11, Violet);
    private readonly Button mode;
    private readonly Button refresh;
    private readonly Button exit;
    private readonly MessageEditor messageEditor;
    private readonly MessageCaption messageCaption;
    private readonly Border messageCard;
    private PetSpeech speech;
    private bool revealWhileEditing, replacingMessage, messageWasVisible;
    private readonly List<(TextBlock Text, DateTimeOffset? Reset)> countdowns = new();
    private (AccountStatus Data, bool Loading, bool Quota, bool Reset)? shownStatus;
    private (AccountStatus Data, bool Loading)? deferredStatus;
    private QuotaPreviewBar? activeQuota;
    private bool fallingCard;
    private DateTimeOffset? nextReset;
    private bool pendingSettings, viewSwitched;
    private double displayedHeight, startHeight, targetHeight, startOffset, targetOffset, revealStarted;
    private const double FadeOutTime = .09, StretchTime = .33, FadeInTime = .15;
    private const double PanelPadding = 16;

    public PetMenu(PetSettings settings, Action<bool> changeSettings, Action close, Action update, Action exitApp)
    {
        preferences = settings;
        Title = PetWindow.DisplayName + " · 状态";
        Width = 322;
        Height = 515;
        SizeToContent = SizeToContent.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Opacity = settings.MenuOpacity;
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable, Microsoft YaHei UI");
        UseLayoutRounding = true;
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"/{typeof(PetMenu).Assembly.GetName().Name};component/src/UI/PetControls.xaml", UriKind.Relative)
        });
        messageEditor = new MessageEditor
        {
            Style = (Style)FindResource("PetMessageEditor"),
            FontFamily = FontFamily, FontSize = 12, FontWeight = FontWeights.Normal,
            Foreground = Muted, CaretBrush = Muted
        };
        AutomationProperties.SetName(messageEditor, "留言");
        messageCaption = new MessageCaption(messageEditor);
        messageCard = MakeCard(new Grid { Children = { messageEditor, messageCaption } });
        messageEditor.IsKeyboardFocusWithinChanged += (_, _) =>
        {
            revealWhileEditing = false;
            UpdateMessageCaption();
        };
        messageEditor.TextChanged += (_, _) =>
        {
            if (replacingMessage) return;
            revealWhileEditing = false;
            UpdateMessageCaption();
        };
        messageEditor.TextRemoved += (before, start, length) =>
        {
            if (!replacingMessage && ShowsMessage) messageCaption.ScatterDeletedText(before, start, length, MessageTime);
        };
        messageEditor.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Return || !ShowsMessage) return;
            e.Handled = true;
            string outgoing = ClearMessage(revealPrompt: false);
            UpdateMessageCaption(outgoing);
            int frameRate = outgoing switch
            {
                "120" => 120,
                _ when string.Equals(outgoing, "Unlimited", StringComparison.OrdinalIgnoreCase) => 0,
                _ => preferences.FrameRate
            };
            if (frameRate == preferences.FrameRate) return;
            preferences.FrameRate = frameRate;
            changeSettings(false);
        };
        messageCard.PreviewMouseLeftButtonDown += (_, _) =>
        {
            revealWhileEditing = false;
            if (messageEditor.IsKeyboardFocusWithin) UpdateMessageCaption();
        };
        messageCard.MouseLeftButtonDown += (_, e) =>
        {
            messageEditor.Focus();
            messageEditor.CaretIndex = e.GetPosition(messageEditor).X < 0 ? 0 : messageEditor.Text.Length;
            e.Handled = true;
        };

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14), LastChildFill = true };
        var dismiss = ActionButton("×", close, "关闭菜单", 32);
        dismiss.FontSize = 19;
        DockPanel.SetDock(dismiss, Dock.Right);
        header.Children.Add(dismiss);
        var identity = new Border
        {
            Width = 34, Height = 34, Margin = new Thickness(0, 0, 10, 0),
            Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M14,1 L16,10 23,14 16,17 14,25 11,17 4,14 11,10 Z M23,3 L24,6 27,7 24,8 23,11 22,8 19,7 22,6 Z"),
                Width = 19, Height = 19, Fill = Violet, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        DockPanel.SetDock(identity, Dock.Left);
        header.Children.Add(identity);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);
        body.Children.Add(header);
        body.Children.Add(status);
        body.Children.Add(settingsView);

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = false };
        mode = ActionButton("设置", Toggle, "打开设置");
        DockPanel.SetDock(mode, Dock.Right);
        footer.Children.Add(mode);
        refresh = ActionButton("刷新", update, "刷新 ChatGPT 状态");
        DockPanel.SetDock(refresh, Dock.Left);
        footer.Children.Add(refresh);
        exit = ActionButton("退出桌宠", exitApp, "退出桌宠");
        DockPanel.SetDock(exit, Dock.Left);
        footer.Children.Add(exit);
        body.Children.Add(footer);
        saveError.Visibility = Visibility.Collapsed;
        saveError.Margin = new Thickness(0, 8, 0, 0);
        body.Children.Add(saveError);

        var shell = new Border
        {
            Background = Surface, BorderBrush = Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(19), IsHitTestVisible = false,
            RenderTransform = new TransformGroup { Children = { shellScale, viewOffset } }
        };
        viewport = new ScrollViewer
        {
            Margin = new Thickness(PanelPadding, PanelPadding, PanelPadding, 0), VerticalAlignment = VerticalAlignment.Top,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = body, RenderTransform = viewOffset
        };
        revealStop0 = new GradientStop(Colors.Black, 0);
        revealStop1 = new GradientStop(Colors.Transparent, 0);
        revealMask = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, Height),
            EndPoint = new Point(Width, 0),
            GradientStops = { revealStop0, revealStop1 }
        };
        panelRoot = new Grid { Children = { shell, viewport } };
        Content = new Grid { ClipToBounds = true, Children = { panelRoot, starlight } };
        settingsView.Children.Add(AddSlider("菜单不透明度", .45, 1, settings.MenuOpacity,
            value => { preferences.MenuOpacity = value; changeSettings(false); }));
        settingsView.Children.Add(AddSlider("角色大小", .65, 1.65, settings.Scale,
            value => { preferences.Scale = value; changeSettings(false); }));
        settingsView.Children.Add(AddToggle("剩余额度", settings.ShowQuota,
            value =>
            {
                if (preferences.ShowQuota == value) return;
                preferences.ShowQuota = value;
                messageEditor.Clear();
                changeSettings(true);
            }));
        settingsView.Children.Add(AddToggle("重置倒计时", settings.ShowReset,
            value =>
            {
                if (preferences.ShowReset == value) return;
                preferences.ShowReset = value;
                messageEditor.Clear();
                changeSettings(true);
            }));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            if (!IsTransitioning)
            {
                if (InSettings) ChangeView(false, true);
                else close();
            }
            e.Handled = true;
        };
        ReturnToStatus();
        UpdateMessageCaption();
    }

    public bool InSettings => settingsView.Visibility == Visibility.Visible;
    public bool IsTransitioning => viewClock.IsRunning;
    public bool IsOpenOrOpening => IsVisible && revealState is RevealState.Opening or RevealState.Open;
    public bool IsClosing => revealState == RevealState.Closing;
    public bool IsQuotaPreviewActive => activeQuota is not null;
    public bool IsEditingMessage => IsActive && messageEditor.IsKeyboardFocusWithin;
    public bool CanRefresh => !fallingCard && !IsQuotaPreviewActive && !IsTransitioning && !InSettings && !IsClosing;
    public (double From, double To) ViewHeights => IsTransitioning && viewSwitched ?
        (startHeight, targetHeight) : (displayedHeight, displayedHeight);
    public event Action? PlacementChanged;

    public void BeginOpenAnimation()
    {
        pendingCloseCallback = null;
        revealState = RevealState.Opening;
        panelRoot.Opacity = 1;
        panelRoot.IsHitTestVisible = true;
        revealClock.Restart();
        lastRevealElapsed = 0;
        starlight.Start(closing: false);
        ApplyDiagonalMask(-SweepFeather, closing: false);
    }

    public void BeginCloseAnimation(Action? onClosed = null)
    {
        if (!IsVisible || revealState == RevealState.Hidden)
        {
            onClosed?.Invoke();
            return;
        }
        if (revealState == RevealState.Closing)
        {
            pendingCloseCallback += onClosed;
            return;
        }
        pendingCloseCallback = onClosed;
        revealState = RevealState.Closing;
        panelRoot.IsHitTestVisible = false;
        activeQuota?.ResetPreview();
        revealClock.Restart();
        lastRevealElapsed = 0;
        starlight.Start(closing: true);
        ApplyDiagonalMask(-SweepFeather, closing: true);
    }

    private Rect CurrentPanelRect()
    {
        double h = Math.Clamp(displayedHeight > 0 ? displayedHeight : Height, 1, Height);
        return new Rect(0, viewOffset.Y, Width, h);
    }

    private void ApplyDiagonalMask(double front, bool closing)
    {
        Rect rect = CurrentPanelRect();
        revealMask.StartPoint = new Point(rect.Left, rect.Bottom);
        revealMask.EndPoint = new Point(rect.Right, rect.Top);
        revealStop0.Color = closing ? Colors.Transparent : Colors.Black;
        revealStop1.Color = closing ? Colors.Black : Colors.Transparent;
        revealStop0.Offset = front - SweepFeather;
        revealStop1.Offset = front + SweepFeather;
        if (!ReferenceEquals(panelRoot.OpacityMask, revealMask)) panelRoot.OpacityMask = revealMask;
    }

    private void AdvanceReveal()
    {
        if (revealState == RevealState.Hidden) return;
        double elapsed = revealClock.Elapsed.TotalSeconds;
        double delta = Math.Clamp(elapsed - lastRevealElapsed, 0, .05);
        lastRevealElapsed = elapsed;
        Rect rect = CurrentPanelRect();

        if (revealState == RevealState.Opening)
        {
            double raw = Math.Clamp(elapsed / RevealSweepDuration, 0, 1);
            double eased = raw * raw * (3 - 2 * raw);
            double front = -SweepFeather + (1 + 2 * SweepFeather) * eased;
            if (raw < 1)
            {
                ApplyDiagonalMask(front, closing: false);
                double intensity = Math.Sin(Math.PI * Math.Pow(raw, .85));
                starlight.Update(rect, front, intensity, delta, spawn: raw > .01 && raw < .99);
            }
            else
            {
                panelRoot.OpacityMask = null;
                revealState = RevealState.Open;
                starlight.Update(rect, 1 + SweepFeather, 0, delta, spawn: false);
            }
            return;
        }

        if (revealState == RevealState.Open)
        {
            if (starlight.HasActiveSparks)
                starlight.Update(rect, 1 + SweepFeather, 0, delta, spawn: false);
            else if (revealClock.IsRunning)
                revealClock.Reset();
            return;
        }

        if (revealState == RevealState.Closing)
        {
            double raw = Math.Clamp(elapsed / CloseSweepDuration, 0, 1);
            double eased = raw * raw * (3 - 2 * raw);
            double front = -SweepFeather + (1 + 2 * SweepFeather) * eased;
            if (raw < 1)
            {
                ApplyDiagonalMask(front, closing: true);
                double intensity = Math.Sin(Math.PI * Math.Pow(raw, .85));
                starlight.Update(rect, front, intensity, delta, spawn: raw > .01 && raw < .99);
            }
            else
            {
                panelRoot.Opacity = 0;
                panelRoot.OpacityMask = null;
                starlight.Update(rect, 1 + SweepFeather, 0, delta, spawn: false);
                if (!starlight.HasActiveSparks)
                {
                    revealState = RevealState.Hidden;
                    revealClock.Reset();
                    starlight.Reset();
                    panelRoot.Opacity = 1;
                    panelRoot.IsHitTestVisible = true;
                    Hide();
                    ReturnToStatus();
                    var callback = pendingCloseCallback;
                    pendingCloseCallback = null;
                    callback?.Invoke();
                }
            }
        }
    }

    private bool ShowsMessage => messageCard.IsVisible && !IsTransitioning && !InSettings &&
        !preferences.ShowQuota && !preferences.ShowReset;

    private static double MessageTime => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    internal void SetSpeech(PetSpeech next)
    {
        bool visible = ShowsMessage;
        bool openingDuringReaction = visible && !messageWasVisible && next != PetSpeech.Normal;
        messageWasVisible = visible;
        if (speech == next && !openingDuringReaction) return;
        speech = next;
        if (!visible)
        {
            UpdateMessageCaption();
            return;
        }
        UpdateMessageCaption(ClearMessage(revealPrompt: true));
    }

    private string ClearMessage(bool revealPrompt)
    {
        string outgoing = messageEditor.Text;
        replacingMessage = true;
        try
        {
            if (outgoing.Length > 0) messageEditor.Clear();
            revealWhileEditing = revealPrompt;
        }
        finally { replacingMessage = false; }
        return outgoing;
    }

    private void UpdateMessageCaption(string leavingEdit = "")
    {
        string line = messageEditor.Text.Length == 0 && (revealWhileEditing || !messageEditor.IsKeyboardFocusWithin)
            ? PetDialogue.Text(speech) : "";
        messageCaption.ShowText(line, MessageTime, ShowsMessage, leavingEdit);
    }

    public void SetViewOffsets(double from, double to)
    {
        (startOffset, targetOffset) = (from, to);
        if (!IsTransitioning || !viewSwitched) PresentFrame(displayedHeight, to);
    }

    public void ReturnToStatus()
        => ChangeView(false, false);

    private void Toggle()
        => ChangeView(!InSettings, true);

    private void ChangeView(bool settings, bool animate)
    {
        activeQuota?.ResetPreview();
        if (!animate || !IsVisible)
        {
            viewClock.Reset();
            ApplyView(settings);
            UpdateHeight();
            body.Opacity = 1;
            body.IsHitTestVisible = true;
            UpdateRefreshButton();
            return;
        }
        if (IsTransitioning) return;

        startHeight = displayedHeight;
        pendingSettings = settings;
        viewSwitched = false;
        revealStarted = double.NaN;
        body.IsHitTestVisible = false;
        viewClock.Start();
        UpdateRefreshButton();
    }

    public void AdvanceView()
    {
        AdvanceReveal();
        if (!IsVisible) return;
        activeQuota?.Advance();
        if (messageCaption.IsVisible) messageCaption.Advance(MessageTime);
        if (!IsTransitioning) return;
        double elapsed = viewClock.Elapsed.TotalSeconds;
        if (elapsed < FadeOutTime)
        {
            double progress = elapsed / FadeOutTime;
            body.Opacity = 1 - progress * progress;
            return;
        }
        if (!viewSwitched)
        {
            viewSwitched = true;
            body.Opacity = 0;
            ApplyView(pendingSettings);
            targetHeight = MeasureHeight();
            // Lay out the target page while invisible, on the same native surface as the old page.
            viewport.Height = targetHeight - 2 * PanelPadding;
            PlacementChanged?.Invoke();
        }

        double resizeProgress = Math.Clamp((elapsed - FadeOutTime) / StretchTime, 0, 1);
        double eased = ElasticResize(resizeProgress);
        PresentFrame(startHeight + (targetHeight - startHeight) * eased,
            startOffset + (targetOffset - startOffset) * eased);
        if (resizeProgress < 1) return;

        if (double.IsNaN(revealStarted))
        {
            // Let composition present the settled panel once before any text becomes visible.
            revealStarted = elapsed;
            return;
        }
        double fade = Math.Clamp((elapsed - revealStarted) / FadeInTime, 0, 1);
        body.Opacity = 1 - (1 - fade) * (1 - fade);
        if (fade >= 1)
        {
            displayedHeight = targetHeight;
            viewClock.Reset();
            body.IsHitTestVisible = true;
            UpdateRefreshButton();
        }
    }

    private void PresentFrame(double visibleHeight, double offset)
    {
        double shown = Math.Clamp(visibleHeight, 1, Height);
        double scale = shown / Height;
        if (shellScale.ScaleY != scale) shellScale.ScaleY = scale;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleY;
        double y = Math.Round(Math.Clamp(offset, 0, Height - shown) * dpi) / dpi;
        if (viewOffset.Y != y) viewOffset.Y = y;
    }

    internal static double ElasticResize(double progress)
    {
        double remaining = progress - 1;
        return 1 + 1.80 * remaining * remaining * remaining + .80 * remaining * remaining;
    }

    private void ApplyView(bool settings)
    {
        title.Text = settings ? "设置" : PetWindow.DisplayName;
        Title = settings ? "设置" : PetWindow.DisplayName + " · 状态";
        settingsView.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        status.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
        mode.Content = settings ? "返回" : "设置";
        AutomationProperties.SetName(mode, settings ? "返回状态" : "打开设置");
        refresh.Visibility = !settings && (preferences.ShowQuota || preferences.ShowReset)
            ? Visibility.Visible : Visibility.Collapsed;
        exit.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        UpdateMessageCaption();
        viewport.ScrollToTop();
    }

    private double MeasureHeight()
    {
        const double framePadding = 2 * PanelPadding;
        // Status cards can change before the layout pass propagates the child's new height.
        body.InvalidateMeasure();
        body.Measure(new Size(Width - framePadding, double.PositiveInfinity));
        return Math.Ceiling(Math.Min(Height, body.DesiredSize.Height + framePadding));
    }

    private void UpdateHeight()
    {
        if (IsTransitioning) return;
        double measured = MeasureHeight();
        if (displayedHeight == measured) return;
        displayedHeight = measured;
        viewport.Height = displayedHeight - 2 * PanelPadding;
        PresentFrame(displayedHeight, targetOffset);
        PlacementChanged?.Invoke();
    }

    public void ReportSave(bool ok)
    {
        Visibility next = ok ? Visibility.Collapsed : Visibility.Visible;
        if (saveError.Visibility == next) return;
        saveError.Visibility = next;
        UpdateHeight();
    }

    public StatusSnapshot? CaptureStatus()
    {
        if (!IsVisible || !CanRefresh || status.Opacity <= 0 ||
            status.ActualWidth <= 0 || status.ActualHeight <= 0) return null;
        var dpi = VisualTreeHelper.GetDpi(status);
        var rect = new Rect(0, 0, status.ActualWidth, status.ActualHeight);
        Vector layoutOffset = VisualTreeHelper.GetOffset(status);
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            var fill = new VisualBrush(status)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(new Point(layoutOffset.X, layoutOffset.Y), rect.Size)
            };
            dc.DrawRectangle(fill, null, rect);
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(rect.Width * dpi.DpiScaleX),
            (int)Math.Ceiling(rect.Height * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return new StatusSnapshot(bitmap, rect.Size, status.PointToScreen(new Point()), Opacity);
    }

    public void SetRefreshLocked(bool locked)
    {
        fallingCard = locked;
        UpdateRefreshButton();
    }

    private void UpdateRefreshButton() => refresh.IsEnabled = CanRefresh;

    private bool MayStartQuota(QuotaPreviewBar bar) => IsVisible && !InSettings && !IsTransitioning &&
        (activeQuota is null || ReferenceEquals(activeQuota, bar));

    private void QuotaPreviewChanged(QuotaPreviewBar bar)
    {
        if (bar.IsBusy) activeQuota = bar;
        else if (ReferenceEquals(activeQuota, bar)) activeQuota = null;
        UpdateRefreshButton();
        if (activeQuota is null && deferredStatus is { } next)
        {
            deferredStatus = null;
            RenderStatus(next.Data, next.Loading);
        }
    }

    public void RenderStatus(AccountStatus data, bool loading)
    {
        if (IsTransitioning) return;
        var now = DateTimeOffset.UtcNow;
        if (activeQuota is { } preview)
        {
            deferredStatus = (data, loading);
            QuotaWindow? selected = null;
            foreach (var window in data.Windows)
            {
                if (!string.Equals(window.Label, preview.QuotaLabel, StringComparison.Ordinal)) continue;
                selected = window;
                break;
            }
            preview.SetActual(selected is null ? null : Remaining(selected, now));
            return;
        }
        var presentation = (data, loading, preferences.ShowQuota, preferences.ShowReset);
        if (!preferences.ShowQuota && !preferences.ShowReset && shownStatus is { Quota: false, Reset: false }) return;
        if (shownStatus == presentation && (nextReset is null || now < nextReset))
        {
            foreach (var countdown in countdowns)
            {
                string value = CountDown(countdown.Reset, now);
                if (countdown.Text.Text != value) countdown.Text.Text = value;
            }
            return;
        }
        shownStatus = presentation;
        nextReset = null;
        countdowns.Clear();
        status.Children.Clear();
        if (preferences.ShowQuota || preferences.ShowReset)
        {
            var quota = new StackPanel();
            if (data.Windows.Count == 0)
            {
                if (preferences.ShowQuota) quota.Children.Add(QuotaBar(null, null));
                if (preferences.ShowReset)
                    quota.Children.Add(Text(loading ? "正在读取重置时间…" : "重置时间暂不可用", 12, Muted));
            }
            else
            {
                foreach (var window in data.Windows)
                {
                    bool expired = window.Reset is DateTimeOffset reset && reset <= now;
                    var group = new StackPanel { Margin = new Thickness(0, quota.Children.Count > 0 ? 12 : 0, 0, 0) };
                    // Keep a label only when the account has several independent limits to identify.
                    if (data.Windows.Count > 1)
                    {
                        var name = Text(window.Label, 11, Muted);
                        name.Margin = new Thickness(0, 0, 0, 4);
                        group.Children.Add(name);
                    }
                    if (preferences.ShowQuota) group.Children.Add(QuotaBar(window.Label, Remaining(window, now)));
                    if (!expired && window.Reset is DateTimeOffset deadline && (nextReset is null || deadline < nextReset))
                        nextReset = deadline;
                    if (preferences.ShowReset)
                    {
                        var countdown = Text(CountDown(window.Reset, now), 12, Muted);
                        countdowns.Add((countdown, window.Reset));
                        group.Children.Add(countdown);
                    }
                    quota.Children.Add(group);
                }
            }
            status.Children.Add(MakeCard(quota));
        }

        else status.Children.Add(messageCard);
        UpdateHeight();
    }

    private static double? Remaining(QuotaWindow window, DateTimeOffset now) =>
        window.Reset is DateTimeOffset deadline && deadline <= now ? null : window.Remaining;

    private QuotaPreviewBar QuotaBar(string? label, double? value)
    {
        var bar = new QuotaPreviewBar(label, value, MayStartQuota, QuotaPreviewChanged)
        {
            Height = 19, FontSize = 14, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, preferences.ShowReset ? 7 : 0)
        };
        AutomationProperties.SetName(bar, value is null ? "剩余额度暂不可用" : "剩余额度");
        return bar;
    }

    private static string CountDown(DateTimeOffset? reset, DateTimeOffset now)
    {
        if (reset is null) return "重置时间暂不可用";
        TimeSpan left = reset.Value - now;
        if (left <= TimeSpan.Zero) return "等待刷新";
        if (left.Days > 0) return $"距重置 {left.Days} 天 {left.Hours} 小时";
        if (left.Hours > 0) return $"距重置 {left.Hours} 小时 {left.Minutes:00} 分";
        return $"距重置 {left.Minutes:00} 分 {left.Seconds:00} 秒";
    }

    private static string Percent(double value) =>
        Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static Border MakeCard(UIElement content) => new()
    {
        Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12), Padding = new Thickness(12),
        Child = content
    };

    private static TextBlock Text(string value, double size, Brush color, bool semibold = false) => new()
    {
        Text = value, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap,
        FontWeight = semibold ? FontWeights.SemiBold : FontWeights.Normal
    };

    private static Button ActionButton(string label, Action click, string name, double minWidth = 52)
    {
        var button = new Button
        {
            Content = label, Height = 32, MinWidth = minWidth, Padding = new Thickness(9, 0, 9, 0),
            Foreground = White, Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1),
            FontSize = 12, Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var shell = new FrameworkElementFactory(typeof(Border), "shell");
        shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        shell.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        shell.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        shell.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
        shell.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = shell };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, ButtonHover, "shell"));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Violet, "shell"));
        template.Triggers.Add(focus);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, .5, "shell"));
        template.Triggers.Add(disabled);
        button.Template = template;
        button.Click += (_, _) => click();
        AutomationProperties.SetName(button, name);
        return button;
    }

    private UIElement AddSlider(string label, double minimum, double maximum, double value, Action<double> change)
    {
        var group = new StackPanel();
        var caption = new DockPanel { LastChildFill = true };
        var amount = Text(Percent(value * 100), 12, Violet, true);
        DockPanel.SetDock(amount, Dock.Right);
        caption.Children.Add(amount);
        caption.Children.Add(Text(label, 13, White, true));
        group.Children.Add(caption);
        var slider = new Slider
        {
            Minimum = minimum, Maximum = maximum, Value = value,
            TickFrequency = .01, IsSnapToTickEnabled = true, SmallChange = .01, LargeChange = .1,
            IsMoveToPointEnabled = true, Margin = new Thickness(0, 5, 0, 0),
            Style = (Style)FindResource("PetSlider")
        };
        AutomationProperties.SetName(slider, label);
        slider.ValueChanged += (_, e) => { amount.Text = Percent(e.NewValue * 100); change(e.NewValue); };
        group.Children.Add(slider);
        var card = MakeCard(group);
        card.Margin = new Thickness(0, 0, 0, 7);
        return card;
    }

    private UIElement AddToggle(string label, bool value, Action<bool> change)
    {
        var checkbox = new CheckBox
        {
            Content = label, IsChecked = value, Foreground = White, FontSize = 13,
            Margin = new Thickness(3, 2, 0, 2), Cursor = Cursors.Hand,
            Style = (Style)FindResource("PetCheckbox")
        };
        checkbox.Checked += (_, _) => change(true);
        checkbox.Unchecked += (_, _) => change(false);
        return checkbox;
    }
}
