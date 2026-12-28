using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// Makes one line of text smaller when it does not fit, down to a limit. Below the limit the text
/// itself shortens with an ellipsis.
/// </summary>
internal sealed class ShrinkToFit : Decorator
{
    public static readonly DependencyProperty MinimumScaleProperty = DependencyProperty.Register(
        nameof(MinimumScale),
        typeof(double),
        typeof(ShrinkToFit),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private double _scale = 1;

    public double MinimumScale
    {
        get => (double)GetValue(MinimumScaleProperty);
        set => SetValue(MinimumScaleProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is not { } child)
        {
            return default;
        }

        child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var natural = child.DesiredSize;
        _scale = natural.Width > constraint.Width && natural.Width > 0
            ? Math.Clamp(constraint.Width / natural.Width, MinimumScale, 1)
            : 1;
        if (natural.Width * _scale > constraint.Width)
        {
            child.Measure(new Size(constraint.Width / _scale, double.PositiveInfinity));
        }

        return new Size(
            Math.Min(child.DesiredSize.Width * _scale, constraint.Width),
            Math.Min(child.DesiredSize.Height * _scale, constraint.Height));
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is { } child)
        {
            child.RenderTransform = _scale < 1 ? new ScaleTransform(_scale, _scale) : Transform.Identity;
            child.Arrange(new Rect(0, 0, arrangeSize.Width / _scale, child.DesiredSize.Height));
        }

        return arrangeSize;
    }
}
