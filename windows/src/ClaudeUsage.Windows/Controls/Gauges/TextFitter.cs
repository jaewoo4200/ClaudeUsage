using System.Windows;
using System.Windows.Controls;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// Reduces the font size of its text until it fits, down to a smallest share of the full size, and
/// only then trims. This is what <c>minimumScaleFactor</c> does on macOS.
/// </summary>
internal sealed class TextFitter : Decorator
{
    private const double Step = 0.05;
    private const double Tolerance = 0.01;

    private readonly TextBlock _text;
    private readonly double _fontSize;
    private readonly double _minimumScale;
    private readonly int _maximumLines;

    public TextFitter(TextBlock text, int maximumLines, double minimumScale)
    {
        _text = text;
        _fontSize = text.FontSize;
        _minimumScale = minimumScale;
        _maximumLines = maximumLines;
        text.TextWrapping = maximumLines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        Child = text;
    }

    public TextBlock Text => _text;

    protected override WpfSize MeasureOverride(WpfSize constraint)
    {
        for (var scale = 1d; ; scale -= Step)
        {
            var isSmallest = scale - Step < _minimumScale - Tolerance;
            Apply(_fontSize * scale);
            if (Fits(constraint.Width))
            {
                break;
            }

            if (isSmallest)
            {
                _text.MaxHeight = _maximumLines * _text.LineHeight;
                break;
            }
        }

        _text.Measure(constraint);
        return _text.DesiredSize;
    }

    private void Apply(double fontSize)
    {
        _text.ClearValue(MaxHeightProperty);
        if (Math.Abs(_text.FontSize - fontSize) > Tolerance)
        {
            UiText.SetSize(_text, fontSize);
        }
    }

    private bool Fits(double width)
    {
        if (_maximumLines == 1)
        {
            _text.Measure(new WpfSize(double.PositiveInfinity, double.PositiveInfinity));
            return _text.DesiredSize.Width <= width + Tolerance;
        }

        _text.Measure(new WpfSize(width, double.PositiveInfinity));
        return _text.DesiredSize.Height <= (_maximumLines * _text.LineHeight) + Tolerance;
    }
}
