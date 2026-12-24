using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Shrinks a line of text that does not fit, down to <see cref="MinimumScale"/>. Below that the
/// text keeps the smallest size and is trimmed by its own <see cref="TextTrimming"/>.
/// </summary>
public sealed class ShrinkingText : Decorator
{
    public static readonly DependencyProperty MinimumScaleProperty = DependencyProperty.Register(
        nameof(MinimumScale),
        typeof(double),
        typeof(ShrinkingText),
        new FrameworkPropertyMetadata(0.78, FrameworkPropertyMetadataOptions.AffectsMeasure),
        value => value is > 0d and <= 1d);

    private readonly ScaleTransform _scale = new();

    public double MinimumScale
    {
        get => (double)GetValue(MinimumScaleProperty);
        set => SetValue(MinimumScaleProperty, value);
    }

    protected override WpfSize MeasureOverride(WpfSize constraint)
    {
        if (Child is not { } child)
        {
            return default;
        }

        child.RenderTransform = _scale;
        child.Measure(new WpfSize(double.PositiveInfinity, double.PositiveInfinity));
        var wanted = child.DesiredSize.Width;
        var scale = wanted > constraint.Width
            ? Math.Max(MinimumScale, constraint.Width / wanted)
            : 1;
        if (wanted * scale > constraint.Width)
        {
            child.Measure(new WpfSize(constraint.Width / scale, double.PositiveInfinity));
        }

        _scale.ScaleX = scale;
        _scale.ScaleY = scale;
        return new WpfSize(child.DesiredSize.Width * scale, child.DesiredSize.Height * scale);
    }

    protected override WpfSize ArrangeOverride(WpfSize arrangeSize)
    {
        if (Child is { } child)
        {
            var size = child.DesiredSize;
            child.Arrange(new Rect(
                Math.Max(0, arrangeSize.Width - size.Width * _scale.ScaleX),
                Math.Max(0, (arrangeSize.Height - size.Height * _scale.ScaleY) / 2),
                size.Width,
                size.Height));
        }

        return arrangeSize;
    }
}
