using System.Windows;
using System.Windows.Controls;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// A label on the left and a value on the right that share the baseline of their first line. The
/// value keeps its full width; the label wraps or is trimmed in what is left.
/// </summary>
public sealed class BaselineRow : System.Windows.Controls.Panel
{
    private const double Gap = 8;

    protected override WpfSize MeasureOverride(WpfSize availableSize)
    {
        if (Label is not { } label)
        {
            return default;
        }

        var valueWidth = 0d;
        if (Value is { } value)
        {
            value.Measure(new WpfSize(double.PositiveInfinity, availableSize.Height));
            valueWidth = value.DesiredSize.Width + Gap;
        }

        label.Measure(new WpfSize(Math.Max(0, availableSize.Width - valueWidth), availableSize.Height));
        var (labelTop, valueTop) = Tops();
        return new WpfSize(
            label.DesiredSize.Width + valueWidth,
            Math.Max(labelTop + label.DesiredSize.Height, valueTop + (Value?.DesiredSize.Height ?? 0)));
    }

    protected override WpfSize ArrangeOverride(WpfSize finalSize)
    {
        if (Label is not { } label)
        {
            return finalSize;
        }

        var (labelTop, valueTop) = Tops();
        var valueWidth = Value?.DesiredSize.Width ?? 0;
        var labelWidth = Value is null ? finalSize.Width : finalSize.Width - valueWidth - Gap;
        label.Arrange(new Rect(0, labelTop, Math.Max(0, labelWidth), label.DesiredSize.Height));
        Value?.Arrange(new Rect(
            Math.Max(0, finalSize.Width - valueWidth),
            valueTop,
            valueWidth,
            Value.DesiredSize.Height));
        return finalSize;
    }

    private UIElement? Label => InternalChildren.Count > 0 ? InternalChildren[0] : null;

    private UIElement? Value => InternalChildren.Count > 1 ? InternalChildren[1] : null;

    private (double Label, double Value) Tops()
    {
        var label = BaselineOf(Label);
        var value = BaselineOf(Value);
        var baseline = Math.Max(label, value);
        return (baseline - label, baseline - value);
    }

    private static double BaselineOf(UIElement? element) =>
        element is TextBlock text && double.IsFinite(text.BaselineOffset) ? text.BaselineOffset : 0;
}
