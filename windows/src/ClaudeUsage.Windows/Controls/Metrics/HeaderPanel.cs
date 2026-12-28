using System.Windows;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>
/// Icon, name and plan in one row. The line with the name always stays whole and the plan gets
/// what that leaves. A text below the name wraps before the plan is shortened.
/// </summary>
internal sealed class HeaderPanel : System.Windows.Controls.Panel
{
    private readonly FrameworkElement? _icon;
    private readonly FrameworkElement _nameLine;
    private readonly FrameworkElement _text;
    private readonly FrameworkElement _plan;
    private readonly double _gap;

    /// <param name="nameLine">The part of <paramref name="text"/> that stays whole, or all of it.</param>
    /// <param name="gap">The least space between text and plan.</param>
    public HeaderPanel(
        FrameworkElement? icon,
        FrameworkElement nameLine,
        FrameworkElement text,
        FrameworkElement plan,
        double gap)
    {
        (_icon, _nameLine, _text, _plan, _gap) = (icon, nameLine, text, plan, gap);
        if (icon is not null)
        {
            Children.Add(icon);
        }

        Children.Add(text);
        Children.Add(plan);
    }

    private double IconWidth => _icon?.DesiredSize.Width ?? 0;

    protected override WpfSize MeasureOverride(WpfSize availableSize)
    {
        var unlimited = new WpfSize(double.PositiveInfinity, availableSize.Height);
        _icon?.Measure(unlimited);
        _text.Measure(unlimited);
        var room = availableSize.Width - IconWidth - _gap;
        Measure(_plan, room - _nameLine.DesiredSize.Width);
        Measure(_text, room - _plan.DesiredSize.Width);
        return new WpfSize(
            IconWidth + _text.DesiredSize.Width + _gap + _plan.DesiredSize.Width,
            Children.Cast<UIElement>().Max(child => child.DesiredSize.Height));

        void Measure(FrameworkElement element, double width) =>
            element.Measure(new WpfSize(Math.Max(0, width), availableSize.Height));
    }

    protected override WpfSize ArrangeOverride(WpfSize finalSize)
    {
        var planWidth = _plan.DesiredSize.Width;
        var planStart = Math.Max(0, finalSize.Width - planWidth);
        _icon?.Arrange(new Rect(0, 0, IconWidth, finalSize.Height));
        _text.Arrange(new Rect(IconWidth, 0, Math.Max(0, planStart - _gap - IconWidth), finalSize.Height));
        _plan.Arrange(new Rect(planStart, 0, planWidth, finalSize.Height));
        return finalSize;
    }
}
