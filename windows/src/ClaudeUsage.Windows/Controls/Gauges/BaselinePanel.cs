using System.Windows;
using System.Windows.Controls;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// Puts text of different sizes on one baseline: the first children from the left, and optionally
/// the last one at the right edge.
/// </summary>
internal sealed class BaselinePanel : System.Windows.Controls.Panel
{
    /// <summary>Between the children on the left.</summary>
    public double Spacing { get; init; }

    /// <summary>Smallest distance to the child at the right edge.</summary>
    public double MinimumGap { get; init; } = 4;

    public bool HasTrailingChild { get; init; }

    protected override WpfSize MeasureOverride(WpfSize availableSize)
    {
        var unlimited = new WpfSize(double.PositiveInfinity, double.PositiveInfinity);
        var leading = LeadingChildren().ToArray();
        foreach (var child in leading)
        {
            child.Measure(unlimited);
        }

        var width = leading.Sum(child => child.DesiredSize.Width) + (Spacing * Math.Max(0, leading.Length - 1));
        if (TrailingChild() is { } trailing)
        {
            trailing.Measure(new WpfSize(Math.Max(0, availableSize.Width - width - MinimumGap), double.PositiveInfinity));
            width += MinimumGap + trailing.DesiredSize.Width;
        }

        var children = InternalChildren.Cast<UIElement>().ToArray();
        var ascent = children.Select(Baseline).DefaultIfEmpty().Max();
        var descent = children.Select(child => child.DesiredSize.Height - Baseline(child)).DefaultIfEmpty().Max();
        return new WpfSize(Math.Min(width, availableSize.Width), ascent + descent);
    }

    protected override WpfSize ArrangeOverride(WpfSize finalSize)
    {
        var ascent = InternalChildren.Cast<UIElement>().Select(Baseline).DefaultIfEmpty().Max();
        var x = 0d;
        foreach (var child in LeadingChildren())
        {
            child.Arrange(new Rect(new System.Windows.Point(x, ascent - Baseline(child)), child.DesiredSize));
            x += child.DesiredSize.Width + Spacing;
        }

        if (TrailingChild() is { } trailing)
        {
            var left = finalSize.Width - trailing.DesiredSize.Width;
            trailing.Arrange(new Rect(new System.Windows.Point(left, ascent - Baseline(trailing)), trailing.DesiredSize));
        }

        return finalSize;
    }

    private IEnumerable<UIElement> LeadingChildren() =>
        InternalChildren.Cast<UIElement>().Take(InternalChildren.Count - (HasTrailingChild ? 1 : 0));

    private UIElement? TrailingChild() =>
        HasTrailingChild && InternalChildren.Count > 0 ? InternalChildren[^1] : null;

    private static double Baseline(UIElement child) => child switch
    {
        TextBlock text => text.BaselineOffset,
        TextFitter fitter => fitter.Text.BaselineOffset,
        _ => child.DesiredSize.Height,
    };
}
