using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaColor = System.Windows.Media.Color;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// Bold interface text with letter spacing, which WPF text blocks do not offer. It stays in one
/// line and ends with an ellipsis where the room ends, unless it <see cref="Wraps"/>.
/// </summary>
internal sealed class TrackedText : FrameworkElement
{
    /// <summary>Layout rounding may take a part of a pixel, which is no reason to shorten the text.</summary>
    private const double RoundingTolerance = 1;

    private readonly FormattedText[] _characters;
    private readonly FormattedText _ellipsis;
    private readonly string _text;
    private readonly double _tracking;
    private readonly double _lineHeight;
    private readonly double _capHeight;

    public TrackedText(string text, double fontSize, double tracking, MediaColor color)
    {
        _text = text;
        _tracking = tracking;
        _lineHeight = UiText.LineHeight(fontSize);
        _capHeight = UiText.CapRatio * fontSize;
        // Text elements keep surrogate pairs and combined letters together.
        _characters = [.. TextElements(text).Select(Format)];
        _ellipsis = Format("…");
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;

        FormattedText Format(string character) => new(
            character,
            CultureInfo.InvariantCulture,
            System.Windows.FlowDirection.LeftToRight,
            UiText.BoldTypeface,
            fontSize,
            color.ToBrush(),
            pixelsPerDip: 1);
    }

    /// <summary>Whether text that is longer than the room goes on in the next line.</summary>
    public bool Wraps { get; init; }

    protected override WpfSize MeasureOverride(WpfSize availableSize)
    {
        var lines = Wraps ? Lines(availableSize.Width) : [_characters];
        var width = lines.Select(line => line.Sum(Advance)).DefaultIfEmpty().Max();
        return new WpfSize(Math.Min(width, availableSize.Width), Math.Max(lines.Count, 1) * _lineHeight);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var lines = Wraps ? Lines(ActualWidth) : [Fitting()];
        var middle = (ActualHeight - ((lines.Count - 1) * _lineHeight)) / 2;
        foreach (var line in lines)
        {
            DrawLine(drawingContext, line, middle);
            middle += _lineHeight;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TextPeer(this);

    private double Advance(FormattedText character) => character.WidthIncludingTrailingWhitespace + _tracking;

    private void DrawLine(DrawingContext drawingContext, FormattedText[] line, double middle)
    {
        var x = 0d;
        foreach (var character in line)
        {
            var top = middle + (_capHeight / 2) - character.Baseline;
            drawingContext.DrawText(character, new System.Windows.Point(x, top));
            x += Advance(character);
        }
    }

    private FormattedText[] Fitting()
    {
        if (_characters.Sum(Advance) <= ActualWidth + RoundingTolerance)
        {
            return _characters;
        }

        var room = ActualWidth - _ellipsis.Width;
        return [.. _characters.TakeWhile(character => (room -= Advance(character)) >= 0), _ellipsis];
    }

    private List<FormattedText[]> Lines(double room)
    {
        var lines = new List<FormattedText[]>();
        for (var rest = _characters; rest.Length > 0;)
        {
            var line = rest[..LineLength(rest, room)];
            lines.Add(line);
            rest = [.. rest.Skip(line.Length).SkipWhile(IsSpace)];
        }

        return lines;
    }

    /// <summary>
    /// How many characters the next line gets: whole words, or a part of a word that is longer than
    /// the line.
    /// </summary>
    private int LineLength(FormattedText[] text, double room)
    {
        var width = 0d;
        var fitting = text.TakeWhile(character => (width += Advance(character)) <= room + RoundingTolerance).Count();
        if (fitting == text.Length || IsSpace(text[fitting]))
        {
            return Math.Max(fitting, 1);
        }

        var lastSpace = Array.FindLastIndex(text, fitting, IsSpace);
        return Math.Max(lastSpace > 0 ? lastSpace : fitting, 1);
    }

    private static bool IsSpace(FormattedText character) => string.IsNullOrWhiteSpace(character.Text);

    private static IEnumerable<string> TextElements(string text)
    {
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            yield return elements.GetTextElement();
        }
    }

    private sealed class TextPeer(TrackedText owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(TrackedText);

        protected override string GetNameCore() => ((TrackedText)Owner)._text;
    }
}
