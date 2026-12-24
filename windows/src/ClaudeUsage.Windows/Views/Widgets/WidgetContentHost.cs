using System.Windows;
using System.Windows.Controls;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Gives a widget the size it wants, whatever the size of its window is. The window reads
/// <see cref="ContentSize"/> and follows, now or after the user let go of the widget.
/// </summary>
public sealed class WidgetContentHost : Decorator
{
    private WpfSize _limit = new(double.PositiveInfinity, double.PositiveInfinity);

    /// <summary>The room on the monitor. A widget that is larger becomes smaller as a whole.</summary>
    public WpfSize Limit
    {
        get => _limit;
        set
        {
            if (_limit != value)
            {
                _limit = value;
                InvalidateMeasure();
            }
        }
    }

    public WpfSize ContentSize => Child?.DesiredSize ?? default;

    protected override WpfSize MeasureOverride(WpfSize constraint)
    {
        Child?.Measure(Limit);
        return new WpfSize(
            Math.Min(ContentSize.Width, constraint.Width),
            Math.Min(ContentSize.Height, constraint.Height));
    }

    /// <summary>In the middle of a window with the smallest size, otherwise from the top.</summary>
    protected override WpfSize ArrangeOverride(WpfSize arrangeSize)
    {
        var size = ContentSize;
        Child?.Arrange(new Rect(
            new System.Windows.Point(
                Math.Max(0, (arrangeSize.Width - size.Width) / 2),
                Math.Max(0, (arrangeSize.Height - size.Height) / 2)),
            size));
        return arrangeSize;
    }
}
