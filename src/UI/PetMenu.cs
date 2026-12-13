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
using System.Windows.Media.Animation;

namespace DragonPet;

internal sealed class PetMenu : Window
{
    private static readonly Brush Line = DragonArt.Color("#3DAB99D9");
    private static readonly Brush Card = DragonArt.Color("#302B46");
    private static readonly Brush White = DragonArt.Color("#F8F2FF");
    private static readonly Brush Muted = DragonArt.Color("#C6BDD9");
    private static readonly Brush Violet = DragonArt.Color("#DAC4FF");
    private readonly PetSettings preferences;
    private readonly StackPanel body = new();
    private readonly ScrollViewer viewport;
    private readonly Grid panelRoot;
    private readonly MenuStarlightOverlay starlight = new();
    private readonly Border shell;
    private readonly TranslateTransform viewOffset = new();
    private readonly Stopwatch viewClock = new();
    private readonly Stopwatch revealClock = new();
    private readonly LinearGradientBrush revealMask;
    private readonly GradientStop revealStop0, revealStop1;
    private enum RevealState { Hidden, Opening, Open, Closing }
    private RevealState revealState = RevealState.Hidden;
    private double lastRevealElapsed, revealProgress;
    private Action? pendingCloseCallback;
    private const double RevealSweepDuration = .36, CloseSweepDuration = .35, SweepFeather = .075;
    private readonly StackPanel status = new();
    private readonly StackPanel settingsView = new();
    private readonly TextBlock title = Text(PetWindow.DisplayName, 20, White, true);
    private readonly TextBlock saveError = Text("保存失败，请检查设置目录的写入权限。", 11, Violet);
    private readonly Button mode;
    private readonly Button refresh;
    private readonly Button exit;
    private readonly MessageEditor messageEditor;
    private readonly MessageCaption messageCaption;
    private readonly Border messageCard;
    private PetSpeech speech;
    private string idleLine = "";
    private double nextIdleLineAt;
    private double followCaptionHoldUntil;
    private bool replyDuringReaction;
    private double breezeAt, breezeCooldown;
    private int breezeDirection;
    private bool revealWhileEditing, replacingMessage, messageWasVisible;
    private readonly List<(TextBlock Text, DateTimeOffset? Reset)> countdowns = new();
    private (AccountStatus Data, bool Loading, bool Quota, bool Reset)? shownStatus;
    private (AccountStatus Data, bool Loading)? deferredStatus;
    private QuotaPreviewBar? activeQuota;
    private bool fallingCard;
    private DateTimeOffset? nextReset;
    private bool pendingSettings, viewSwitched;
    private double displayedHeight, startHeight, targetHeight, startOffset, targetOffset, revealStarted;
    private const double FadeOutTime = .085, StretchTime = .275, FadeInTime = .16;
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
            if (replacingMessage) return;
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
            string outgoing = SubmitMessage();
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
        var dismiss = ActionButton(null, "CloseIcon", close, "关闭菜单");
        dismiss.Width = dismiss.Height = 32;
        dismiss.Padding = new Thickness(0);
        dismiss.Background = dismiss.BorderBrush = Brushes.Transparent;
        dismiss.Foreground = Muted;
        DockPanel.SetDock(dismiss, Dock.Right);
        header.Children.Add(dismiss);
        var identity = new ContentControl
        {
            ContentTemplate = (DataTemplate)FindResource("MenuStars"),
            Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(identity, Dock.Left);
        header.Children.Add(identity);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);
        body.Children.Add(header);
        body.Children.Add(status);
        body.Children.Add(settingsView);

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = false };
        mode = ActionButton("设置", "SettingsIcon", Toggle, "打开设置");
        mode.Foreground = DragonArt.Color("#291D42");
        mode.Background = (Brush)FindResource("Accent");
        mode.BorderBrush = Brushes.Transparent;
        mode.FontWeight = FontWeights.SemiBold;
        DockPanel.SetDock(mode, Dock.Right);
        footer.Children.Add(mode);
        refresh = ActionButton("刷新", "RefreshIcon", update, "刷新 ChatGPT 状态");
        DockPanel.SetDock(refresh, Dock.Left);
        footer.Children.Add(refresh);
        exit = ActionButton("退出桌宠", "ExitIcon", exitApp, "退出桌宠");
        exit.Foreground = DragonArt.Color("#F2C8DB");
        DockPanel.SetDock(exit, Dock.Left);
        footer.Children.Add(exit);
        body.Children.Add(footer);
        saveError.Visibility = Visibility.Collapsed;
        saveError.Margin = new Thickness(0, 8, 0, 0);
        body.Children.Add(saveError);

        shell = new Border
        {
            Background = (Brush)FindResource("PanelFill"), BorderBrush = (Brush)FindResource("PanelEdge"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(19),
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, RenderTransform = viewOffset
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
        panelRoot = new Grid { Focusable = true, FocusVisualStyle = null, Children = { shell, viewport } };
        KeyboardNavigation.SetIsTabStop(panelRoot, false);
        PreviewMouseLeftButtonDown += (_, _) =>
        {
            if (messageEditor.IsKeyboardFocusWithin && !messageCard.IsMouseOver) panelRoot.Focus();
        };
        Content = new Grid { ClipToBounds = true, Children = { panelRoot, starlight } };
        var sliders = new StackPanel();
        sliders.Children.Add(AddSlider("菜单不透明度", .45, 1, settings.MenuOpacity,
            value => { preferences.MenuOpacity = value; changeSettings(false); }));
        sliders.Children.Add(Divider());
        sliders.Children.Add(AddSlider("角色大小", .65, 1.65, settings.Scale,
            value => { preferences.Scale = value; changeSettings(false); }));
        settingsView.Children.Add(MakeCard(sliders));
        var toggles = new System.Windows.Controls.Primitives.UniformGrid
        {
            Columns = 2, Margin = new Thickness(6, 9, 0, 0)
        };
        settingsView.Children.Add(toggles);
        toggles.Children.Add(AddToggle("剩余额度", settings.ShowQuota,
            value =>
            {
                if (preferences.ShowQuota == value) return;
                preferences.ShowQuota = value;
                replyDuringReaction = false;
                messageEditor.Clear();
                changeSettings(true);
            }));
        toggles.Children.Add(AddToggle("重置倒计时", settings.ShowReset,
            value =>
            {
                if (preferences.ShowReset == value) return;
                preferences.ShowReset = value;
                replyDuringReaction = false;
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
    public double ViewOffset => viewOffset.Y;
    public bool IsOpenOrOpening => IsVisible && revealState is RevealState.Opening or RevealState.Open;
    public bool IsClosing => revealState == RevealState.Closing;
    public bool IsQuotaPreviewActive => activeQuota is not null;
    public bool IsEditingMessage => IsActive && messageEditor.IsKeyboardFocusWithin;
    public bool HasMessageDraft => ShowsMessage && (messageEditor.IsKeyboardFocusWithin || messageEditor.Text.Length > 0);
    public bool CanRefresh => !fallingCard && !IsQuotaPreviewActive && !IsTransitioning && !InSettings && !IsClosing;
    public (double From, double To) ViewHeights => IsTransitioning && viewSwitched ?
        (startHeight, targetHeight) : (displayedHeight, displayedHeight);
    public event Action? PlacementChanged;

    public void BeginOpenAnimation()
    {
        bool freshOpen = revealState == RevealState.Hidden;
        pendingCloseCallback = null;
        revealState = RevealState.Opening;
        if (freshOpen)
        {
            replyDuringReaction = false;
            breezeDirection = 0;
            if (MessageTime > followCaptionHoldUntil) nextIdleLineAt = 0;
            UpdateMessageCaption();
        }
        panelRoot.Opacity = 1;
        panelRoot.IsHitTestVisible = true;
        revealClock.Restart();
        lastRevealElapsed = 0;
        starlight.Start(closing: false);
        ApplyDiagonalMask(SweepFront());
        UpdateRefreshButton();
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
        ApplyDiagonalMask(SweepFront());
    }

    private Rect CurrentPanelRect()
    {
        double h = Math.Clamp(shell.ActualHeight > 0 ? shell.ActualHeight : Height, 1, Height);
        return new Rect(0, viewOffset.Y, Width, h);
    }

    private double SweepFront()
    {
        double eased = revealProgress * revealProgress * (3 - 2 * revealProgress);
        return (1 + 2 * SweepFeather) * eased - SweepFeather;
    }

    private void ApplyDiagonalMask(double front)
    {
        Rect rect = CurrentPanelRect();
        revealMask.StartPoint = new Point(rect.Left, rect.Bottom);
        revealMask.EndPoint = new Point(rect.Right, rect.Top);
        revealStop0.Offset = front - SweepFeather;
        revealStop1.Offset = front + SweepFeather;
        if (!ReferenceEquals(panelRoot.OpacityMask, revealMask)) panelRoot.OpacityMask = revealMask;
    }

    private void AdvanceReveal()
    {
        if (!revealClock.IsRunning) return;
        double elapsed = revealClock.Elapsed.TotalSeconds;
        double delta = elapsed - lastRevealElapsed;
        lastRevealElapsed = elapsed;
        bool closing = IsClosing;
        // The mask always describes the visible portion. Reversing a sweep keeps its exact edge.
        double step = closing ? -delta / CloseSweepDuration : delta / RevealSweepDuration;
        revealProgress = Math.Clamp(revealProgress + step, 0, 1);
        double front = SweepFront();
        bool sweeping = revealProgress is > 0 and < 1;
        if (sweeping) ApplyDiagonalMask(front);
        else
        {
            panelRoot.Opacity = revealProgress;
            panelRoot.OpacityMask = null;
            if (!closing) revealState = RevealState.Open;
        }

        double intensity = Math.Sin(Math.PI * revealProgress);
        starlight.Update(CurrentPanelRect(), front, intensity, Math.Min(delta, .05), spawn: sweeping);
        if (sweeping || starlight.HasActiveSparks) return;

        revealClock.Reset();
        if (!closing) return;
        revealState = RevealState.Hidden;
        starlight.Reset();
        Hide();
        ReturnToStatus();
        var callback = pendingCloseCallback;
        pendingCloseCallback = null;
        callback?.Invoke();
    }

    private bool ShowsMessage => messageCard.IsVisible && !IsTransitioning && !InSettings &&
        !preferences.ShowQuota && !preferences.ShowReset;

    private static double MessageTime => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    internal void SetSpeech(PetSpeech next)
    {
        bool visible = ShowsMessage;
        bool opening = visible && !messageWasVisible;
        messageWasVisible = visible;
        if (speech == next && !(opening && next != PetSpeech.Normal)) return;
        var previous = speech;
        speech = next;
        breezeDirection = 0;
        bool keepReply = replyDuringReaction && next == PetSpeech.Normal;
        replyDuringReaction = false;
        if (keepReply) return;
        if (next == PetSpeech.Normal) nextIdleLineAt = 0;
        // An autonomous gesture finishing while the user types must never eat the draft.
        if (!visible || PetDialogue.IsIdleGesture(next) ||
            (next == PetSpeech.Normal && PetDialogue.IsIdleGesture(previous)))
        {
            UpdateMessageCaption();
            return;
        }
        UpdateMessageCaption(ClearMessage(revealPrompt: true), opening ? PetSpeech.Normal : previous);
    }

    private string SubmitMessage()
    {
        // Focus changes synchronously. Suppress the intermediate caption so the old
        // text scatters and its replacement appears in one starlight transition.
        string outgoing = ClearMessage(revealPrompt: false);
        replyDuringReaction = speech != PetSpeech.Normal;
        SetIdleLine(PetDialogue.OnSubmit(Random.Shared, idleLine, outgoing), MessageTime);
        UpdateMessageCaption(outgoing);
        return outgoing;
    }

    internal void OnFollowModeChanged(bool headFollows)
    {
        if (messageEditor.Text.Length > 0) return;
        double now = MessageTime;
        replyDuringReaction = false;
        revealWhileEditing = true;
        SetIdleLine(PetDialogue.FollowMode(Random.Shared, idleLine, headFollows), now);
        followCaptionHoldUntil = now + 8.0;
        if (ShowsMessage && !IsClosing) UpdateMessageCaption();
    }

    internal void OnBreeze(double impulse)
    {
        double now = MessageTime;
        if (!ShowsMessage || IsClosing || speech != PetSpeech.Normal || now < breezeCooldown ||
            messageEditor.IsKeyboardFocusWithin || messageEditor.Text.Length > 0)
        {
            breezeDirection = 0;
            return;
        }
        int direction = Math.Sign(impulse);
        if (direction == -breezeDirection && now - breezeAt <= 2.5)
        {
            SetIdleLine(PetDialogue.Breeze(Random.Shared, idleLine), now);
            UpdateMessageCaption();
            breezeCooldown = now + 12;
            breezeDirection = 0;
            return;
        }
        breezeDirection = direction;
        breezeAt = now;
    }

    private void SetIdleLine(string line, double now)
    {
        idleLine = line;
        nextIdleLineAt = now + Random.Shared.Next(25, 46);
        breezeDirection = 0;
    }

    private string ClearMessage(bool revealPrompt)
    {
        string outgoing = messageEditor.Text;
        replacingMessage = true;
        try
        {
            if (outgoing.Length > 0) messageEditor.Clear();
            revealWhileEditing = revealPrompt;
            if (!revealPrompt) panelRoot.Focus();
        }
        finally { replacingMessage = false; }
        return outgoing;
    }

    private void UpdateMessageCaption(string leavingEdit = "", PetSpeech justFinished = PetSpeech.Normal)
    {
        double now = MessageTime;
        bool editing = messageEditor.IsKeyboardFocusWithin;
        bool show = messageEditor.Text.Length == 0 && (revealWhileEditing || !editing);
        if (show && speech == PetSpeech.Normal && now >= nextIdleLineAt &&
            !preferences.ShowQuota && !preferences.ShowReset && !InSettings && !IsClosing &&
            (IsVisible || revealState == RevealState.Opening))
        {
            SetIdleLine(PetDialogue.AtRest(Random.Shared, idleLine, DateTime.Now, justFinished), now);
        }
        string caption = replyDuringReaction ? idleLine : PetDialogue.Text(speech, idleLine);
        messageCaption.ShowText(show ? caption : "", now, ShowsMessage, leavingEdit);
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
        viewClock.Restart();
        UpdateRefreshButton();
    }

    public void AdvanceView()
    {
        AdvanceReveal();
        if (!IsVisible) return;
        activeQuota?.Advance();
        if (messageCaption.IsVisible)
        {
            double now = MessageTime;
            if (speech == PetSpeech.Normal && now >= nextIdleLineAt && ShowsMessage && !IsClosing &&
                !messageEditor.IsKeyboardFocusWithin && messageEditor.Text.Length == 0)
                UpdateMessageCaption();
            messageCaption.Advance(now);
        }
        if (!IsTransitioning) return;
        double elapsed = viewClock.Elapsed.TotalSeconds;
        if (elapsed < FadeOutTime)
        {
            double progress = elapsed / FadeOutTime;
            body.Opacity = 1 - progress * progress * (3 - 2 * progress);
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
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleY;
        // Keep border thickness and corner radius constant as the two pages resize.
        double rounded = Math.Round(shown * dpi) / dpi;
        if (shell.Height != rounded) shell.Height = rounded;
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
        if (!settings && InSettings) nextIdleLineAt = 0;
        title.Text = settings ? "设置" : PetWindow.DisplayName;
        Title = settings ? "设置" : PetWindow.DisplayName + " · 状态";
        settingsView.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        status.Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
        mode.Content = settings ? "返回" : "设置";
        mode.Tag = FindResource(settings ? "BackIcon" : "SettingsIcon");
        AutomationProperties.SetName(mode, settings ? "返回状态" : "打开设置");
        UpdateRefreshVisibility();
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
        if (locked && !fallingCard && refresh.Template?.FindName("Icon", refresh) is FrameworkElement icon)
        {
            var spin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(.52))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };
            var rotation = new RotateTransform();
            icon.RenderTransform = rotation;
            rotation.BeginAnimation(RotateTransform.AngleProperty, spin);
        }
        fallingCard = locked;
        UpdateRefreshButton();
    }

    private void UpdateRefreshVisibility() =>
        refresh.Visibility = !InSettings && (preferences.ShowQuota || preferences.ShowReset)
            ? Visibility.Visible : Visibility.Collapsed;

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
        UpdateRefreshVisibility();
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
                    quota.Children.Add(ClockRow(Text(loading ? "正在读取重置时间…" : "重置时间暂不可用", 12, Muted)));
            }
            else
            {
                foreach (var window in data.Windows)
                {
                    bool expired = window.Reset is DateTimeOffset reset && reset <= now;
                    if (quota.Children.Count > 0) quota.Children.Add(Divider());
                    var group = new StackPanel();
                    // Keep a label only when the account has several independent limits to identify.
                    if (data.Windows.Count > 1)
                    {
                        var name = Text(window.Label, 12, White, true);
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
                        group.Children.Add(ClockRow(countdown));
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
            Height = 22, FontSize = 16, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, preferences.ShowReset ? 5 : 0)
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
        CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12),
        Child = content
    };

    private static TextBlock Text(string value, double size, Brush color, bool semibold = false) => new()
    {
        Text = value, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap,
        FontWeight = semibold ? FontWeights.SemiBold : FontWeights.Normal
    };

    private static Border Divider() => new()
    {
        Background = Line, Height = 1, Margin = new Thickness(0, 10, 0, 10)
    };

    private DockPanel ClockRow(TextBlock caption)
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = (Geometry)FindResource("ClockIcon"), Width = 13, Height = 13, Stretch = Stretch.Uniform,
            Stroke = Muted, StrokeThickness = 1.2, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        return new DockPanel { Children = { icon, caption } };
    }

    private Button ActionButton(string? label, string icon, Action click, string name)
    {
        var button = new Button
        {
            Content = label, Tag = FindResource(icon), Style = (Style)FindResource("PetAction")
        };
        button.Click += (_, _) => click();
        AutomationProperties.SetName(button, name);
        return button;
    }

    private UIElement AddSlider(string label, double minimum, double maximum, double value, Action<double> change)
    {
        var group = new StackPanel();
        var caption = new DockPanel { LastChildFill = true };
        var amount = Text(Percent(value * 100), 13, Violet, true);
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
        return group;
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
