using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DragonPet;

internal sealed class QuotaPreviewBar : ProgressBar
{
    internal const double ReturnDuration = .70;
    private const double GrabRadius = 9;
    private const double TrackHeight = 12, ReadoutSpace = 61;
    private static readonly Brush Track = DragonArt.Color("#48415F");
    private static readonly Brush ReadoutColor = DragonArt.Color("#E9D9FF");
    private static readonly Brush Fill = CreateFill();

    private static Brush CreateFill()
    {
        var fill = new LinearGradientBrush(Color.FromRgb(155, 128, 253), Color.FromRgb(232, 197, 255), 0);
        fill.Freeze();
        return fill;
    }
    private readonly Func<QuotaPreviewBar, bool> mayStart;
    private readonly Action<QuotaPreviewBar> stateChanged;
    private readonly Stopwatch recoil = new();
    private readonly DrawingGroup artwork = new();
    private readonly DrawingGroup readout = new();
    private (string Text, Size Size, double Dpi)? drawnReadout;
    private double? actual;
    private bool dragging, moved;
    private double pressedX, grabOffset, releasedValue;
    private double? pendingX;
    private double TrackWidth => Math.Max(0, ActualWidth - (HasValue ? ReadoutSpace : 84));

    public string? QuotaLabel { get; }
    public bool HasValue => actual.HasValue;
    public bool IsBusy => dragging || recoil.IsRunning;

    public QuotaPreviewBar(string? label, double? value, Func<QuotaPreviewBar, bool> mayStart,
        Action<QuotaPreviewBar> stateChanged)
    {
        QuotaLabel = label;
        this.mayStart = mayStart;
        this.stateChanged = stateChanged;
        Template = null;
        Maximum = 100;
        actual = value;
        Value = actual ?? 0;
        SizeChanged += (_, _) => Redraw();
        Unloaded += (_, _) => ResetPreview();
    }

    public void SetActual(double? value)
    {
        if (value == actual) return;
        bool availabilityChanged = value.HasValue != HasValue;
        actual = value;
        if (!IsBusy || value is null) ResetPreview();
        else if (!dragging) BeginRecoil();
        if (availabilityChanged) Redraw();
    }

    public void Advance()
    {
        if (dragging)
        {
            ApplyPendingPointer();
            return;
        }
        if (!recoil.IsRunning || actual is not double target) return;
        double elapsed = recoil.Elapsed.TotalSeconds;
        if (elapsed >= ReturnDuration) ResetPreview();
        else Value = SpringValue(releasedValue, target, elapsed);
    }

    public void ResetPreview()
    {
        bool wasBusy = IsBusy;
        dragging = false;
        pendingX = null;
        recoil.Reset();
        if (IsMouseCaptured) ReleaseMouseCapture();
        Value = actual ?? 0;
        if (wasBusy) stateChanged(this);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        Point pointer = e.GetPosition(this);
        double width = TrackWidth;
        double x = pointer.X;
        double tip = width * Value / 100;
        if (!HasValue || Math.Abs(pointer.Y - ActualHeight / 2) > TrackHeight / 2 ||
            !CanGrab(width, Value, x) || !mayStart(this) || !CaptureMouse()) return;

        pressedX = x;
        grabOffset = Math.Abs(x - tip) <= GrabRadius ? x - tip : 0;
        dragging = true;
        moved = false;
        recoil.Reset();
        stateChanged(this);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging) return;
        pendingX = e.GetPosition(this).X;
        e.Handled = true;
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        if (!dragging) return;
        pendingX = e.GetPosition(this).X;
        ApplyPendingPointer();
        BeginRecoil();
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!dragging) return;
        ApplyPendingPointer();
        BeginRecoil();
    }

    private void ApplyPendingPointer()
    {
        if (pendingX is not double x) return;
        pendingX = null;
        if (!moved && Math.Abs(x - pressedX) < .5) return;
        moved = true;
        double width = TrackWidth;
        if (width > 0) Value = Math.Clamp(100 * (x - grabOffset) / width, 0, 100);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawDrawing(artwork);
        dc.DrawDrawing(readout);
    }

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        Redraw();
        base.OnValueChanged(oldValue, newValue);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Redraw();
    }

    private void Redraw()
    {
        if (ActualHeight <= 0 || ActualWidth <= 0) return;
        // Update the retained drawing so the card's layout is never measured for a preview sample.
        double radius = TrackHeight / 2;
        double top = ActualHeight / 2 - radius;
        double width = TrackWidth;
        using (var dc = artwork.Open())
        {
            dc.DrawRoundedRectangle(Track, null, new Rect(0, top, width, TrackHeight), radius, radius);
            if (Value > 0 && width > 0)
            {
                // Clip even the last few percent to the capsule when the spring approaches zero.
                dc.PushClip(new RectangleGeometry(new Rect(0, top, width, TrackHeight), radius, radius));
                dc.DrawRoundedRectangle(Fill, null, new Rect(0, top, width * Value / 100, TrackHeight), radius, radius);
                dc.Pop();
            }
        }

        var label = (Text: HasValue ? FormatQuota(Value) : "暂不可用", Size: RenderSize,
            Dpi: VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (drawnReadout == label) return;
        drawnReadout = label;
        var text = new FormattedText(label.Text,
            CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), HasValue ? FontSize : 12, ReadoutColor, label.Dpi);
        using var textDrawing = readout.Open();
        textDrawing.DrawText(text, new Point(ActualWidth - text.Width, (ActualHeight - text.Height) / 2));
    }

    internal static string FormatQuota(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "%";

    private void BeginRecoil()
    {
        if (actual is not double target || Math.Abs(Value - target) < .05)
        {
            ResetPreview();
            return;
        }
        dragging = false;
        releasedValue = Value;
        recoil.Restart();
    }

    internal static bool CanGrab(double width, double value, double x) => width > 0 &&
        (Math.Abs(x - width * value / 100) <= GrabRadius || Math.Abs(x - width) <= GrabRadius);

    internal static double SpringValue(double start, double target, double elapsed)
    {
        if (elapsed >= ReturnDuration) return target;
        double t = Math.Max(0, elapsed) / ReturnDuration;
        const double damping = 7.5, frequency = 14.6;
        double offset = Math.Exp(-damping * t) * (Math.Cos(frequency * t) + damping / frequency * Math.Sin(frequency * t));
        return Math.Clamp(target + (start - target) * offset, 0, 100);
    }
}
