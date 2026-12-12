using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

namespace DragonPet;

internal sealed class MessageCaption : FrameworkElement
{
    private const double TextFade = .29;
    private const double StarLifetime = .44;
    private static readonly Brush Lilac = DragonArt.Color("#D9B8FF");
    private static readonly Brush Purple = DragonArt.Color("#AB77E9");
    private static readonly Geometry Star = Geometry.Parse("M0,-1 Q.2,-.24 .8,0 Q.2,.24 0,1 Q-.2,.24 -.8,0 Q-.2,-.24 0,-1Z");

    private readonly MessageEditor editor;
    private readonly List<FadingLine> fading = new();
    private readonly List<StarBurst> deleted = new();
    private string text = "";
    private FormattedText? current;
    private double started = double.NegativeInfinity;
    private double frameTime;
    private bool gathering;

    private readonly record struct FadingLine(FormattedText Text, double Start, double Opacity);
    private readonly record struct StarBurst(double Left, double Width, double Start);

    internal MessageCaption(MessageEditor editor)
    {
        this.editor = editor;
        IsHitTestVisible = false;
        Focusable = false;
    }

    internal void ShowText(string value, double now, bool animate, string leavingEdit = "")
    {
        if (!animate)
        {
            if (value == text && fading.Count == 0 && deleted.Count == 0 && double.IsNegativeInfinity(started)) return;
            fading.Clear();
            deleted.Clear();
            started = double.NegativeInfinity;
            gathering = false;
        }
        else
        {
            if (value == text && leavingEdit.Length == 0) return;
            double opacity = Ease((now - started) / TextFade);
            bool hadText = current is not null && opacity > 0;
            if (hadText) fading.Add(new FadingLine(current!, now, opacity));
            if (leavingEdit.Length > 0) fading.Add(new FadingLine(editor.FormatText(leavingEdit), now, 1));
            gathering = !hadText && leavingEdit.Length == 0;
            started = now;
        }
        text = value;
        current = value.Length == 0 ? null : editor.FormatText(value);
        AutomationProperties.SetHelpText(editor, value);
        Advance(now);
        InvalidateVisual();
    }

    internal void ScatterDeletedText(string before, int start, int length, double now)
    {
        var layout = editor.FormatText(before);
        Geometry? range = layout.BuildHighlightGeometry(new Point(), start, length);
        if (range is null || range.Bounds.IsEmpty) return;
        Rect bounds = range.Bounds;
        deleted.Add(new StarBurst(bounds.Left, Math.Max(2, bounds.Width), now));
        Advance(now);
    }

    internal void Advance(double now)
    {
        if (fading.Count == 0 && deleted.Count == 0 && double.IsNegativeInfinity(started)) return;
        frameTime = now;
        fading.RemoveAll(line => now - line.Start >= StarLifetime);
        deleted.RemoveAll(burst => now - burst.Start >= StarLifetime);
        if (now - started >= StarLifetime) started = double.NegativeInfinity;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, editor.FormatText("字").Height);

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (current is not null) current = editor.FormatText(text);
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        foreach (var line in fading)
        {
            double fade = Ease((frameTime - line.Start) / TextFade);
            DrawLine(dc, line.Text, line.Opacity * (1 - fade), -8 * fade);
        }
        double appear = Ease((frameTime - started) / TextFade);
        if (current is not null) DrawLine(dc, current, appear, 2 * (1 - appear));
        foreach (var line in fading)
            DrawStars(dc, 0, line.Text.Width, (frameTime - line.Start) / StarLifetime, line.Opacity, arriving: false);
        if (gathering && current is not null)
            DrawStars(dc, 0, current.Width, (frameTime - started) / StarLifetime, 1, arriving: true);
        foreach (var burst in deleted)
            DrawStars(dc, burst.Left, burst.Width, (frameTime - burst.Start) / StarLifetime, 1, arriving: false);
    }

    private void DrawLine(DrawingContext dc, FormattedText line, double opacity, double offset)
    {
        if (opacity <= 0) return;
        dc.PushOpacity(opacity);
        double scale = line.Width > ActualWidth && ActualWidth > 0 ? ActualWidth / line.Width : 1;
        if (scale < 1) dc.PushTransform(new ScaleTransform(scale, scale, 0, ActualHeight / 2));
        dc.DrawText(line, new Point(0, (ActualHeight - line.Height) / 2 + offset));
        if (scale < 1) dc.Pop();
        dc.Pop();
    }

    private void DrawStars(DrawingContext dc, double left, double width, double progress, double opacity, bool arriving)
    {
        if (progress <= 0 || progress >= 1 || left >= ActualWidth) return;
        width = Math.Min(width, ActualWidth - left);
        int count = Math.Clamp((int)(width / 8), 4, 26);
        for (int i = 0; i < count; i++)
        {
            double phase = (i * 11 % 17) / 17.0;
            double local = Math.Clamp((progress - .17 * phase) / (1 - .17 * phase), 0, 1);
            if (local <= 0) continue;
            double spread = arriving ? 1 - Ease(local) : 1 - (1 - local) * (1 - local);
            double x = left + ((i + .5) / count) * width + (phase - .4) * 13 * spread;
            double y = ActualHeight * (.22 + .33 * phase) - (8 + 9 * phase) * spread;
            double size = (1.45 + 2.05 * phase) * (.66 + .34 * Math.Sin(Math.PI * local));
            dc.PushOpacity(opacity * .95 * Math.Sin(Math.PI * local));
            dc.PushTransform(new MatrixTransform(size, 0, 0, size, x, y));
            dc.DrawGeometry(i % 3 == 0 ? Purple : Lilac, null, Star);
            dc.Pop();
            dc.Pop();
        }
    }

    private static double Ease(double value)
    {
        double amount = Math.Clamp(value, 0, 1);
        return amount * amount * (3 - 2 * amount);
    }
}
