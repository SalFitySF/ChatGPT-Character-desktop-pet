using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DragonPet;

internal sealed class MessageEditor : TextBox
{
    private static readonly char[] LineBreaks = ['\r', '\n', '\u0085', '\u2028', '\u2029'];
    private const double CaretSpace = 2;
    private bool trimming;
    private string previousText = "";

    internal event Action<string, int, int>? TextRemoved;

    public MessageEditor()
    {
        DataObject.AddPastingHandler(this, LimitPaste);
        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) TrimToLine(0, Text.Length);
        };
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        string before = previousText;
        string edited = previousText = Text;
        if (!trimming)
        {
            var edit = e.Changes.Count == 1 ? e.Changes.First() : null;
            if (edit is { AddedLength: > 0 } && edit.Offset + edit.AddedLength <= Text.Length)
                TrimToLine(edit.Offset, edit.AddedLength);
            else
                TrimToLine(0, Text.Length);
            if (IsKeyboardFocusWithin && before != edited && e.Changes.Any(change => change.RemovedLength > 0))
                ReportRemoval(before, edited, edit);
        }
        base.OnTextChanged(e);
    }

    private void ReportRemoval(string before, string edited, TextChange? change)
    {
        if (change is { RemovedLength: > 0 } && change.Offset <= before.Length - change.RemovedLength &&
            change.Offset <= edited.Length - change.AddedLength &&
            before.AsSpan(0, change.Offset).SequenceEqual(edited.AsSpan(0, change.Offset)) &&
            before.AsSpan(change.Offset + change.RemovedLength).SequenceEqual(edited.AsSpan(change.Offset + change.AddedLength)))
        {
            TextRemoved?.Invoke(before, change.Offset, change.RemovedLength);
            return;
        }

        int start = 0, oldEnd = before.Length, newEnd = edited.Length;
        while (start < oldEnd && start < newEnd && before[start] == edited[start]) start++;
        while (oldEnd > start && newEnd > start && before[oldEnd - 1] == edited[newEnd - 1])
        {
            oldEnd--;
            newEnd--;
        }
        if (oldEnd > start) TextRemoved?.Invoke(before, start, oldEnd - start);
    }

    private void LimitPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText, true) is not string input || ActualWidth <= CaretSpace) return;
        int start = SelectionStart;
        int count = FitPrefix(input, Text[..start], Text[(start + SelectionLength)..]);
        if (count == input.Length) return;
        if (count == 0) e.CancelCommand();
        else
        {
            e.DataObject = new DataObject(DataFormats.UnicodeText, input[..count]);
            e.FormatToApply = DataFormats.UnicodeText;
        }
    }

    private void TrimToLine(int start, int length)
    {
        string text = Text;
        if (ActualWidth <= CaretSpace || Fits(text)) return;

        int end = start + length;
        string before = text[..start], after = text[end..];
        if (!Fits(before + after))
        {
            start = 0;
            end = text.Length;
            before = after = "";
        }

        int keepThrough = start + FitPrefix(text[start..end], before, after);
        int caret = CaretIndex;
        trimming = true;
        try
        {
            Select(keepThrough, end - keepThrough);
            SelectedText = "";
            CaretIndex = caret <= keepThrough ? caret : Math.Max(keepThrough, caret - (end - keepThrough));
        }
        finally { trimming = false; }
    }

    private int FitPrefix(string input, string before, string after)
    {
        int accepted = 0;
        while (accepted < input.Length)
        {
            int next = accepted + StringInfo.GetNextTextElementLength(input.AsSpan(accepted));
            if (!Fits(before + input[..next] + after)) break;
            accepted = next;
        }
        return accepted;
    }

    private bool Fits(string text)
    {
        if (text.Length == 0) return true;
        if (text.IndexOfAny(LineBreaks) >= 0) return false;
        return FormatText(text).WidthIncludingTrailingWhitespace <= ActualWidth - CaretSpace;
    }

    internal FormattedText FormatText(string text) => new(text, Language.GetSpecificCulture(), FlowDirection,
        new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, Foreground, null,
        TextOptions.GetTextFormattingMode(this), VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
