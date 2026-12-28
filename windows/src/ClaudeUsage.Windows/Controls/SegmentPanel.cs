using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Lays segments out like the macOS segmented control. All are as wide as the widest one when that
/// fits; otherwise long names keep their width and the short ones share the rest. A thin line
/// separates two neighbours that are both unselected.
/// </summary>
public sealed class SegmentPanel : System.Windows.Controls.Panel
{
    private const double SeparatorHeight = 14;

    public static readonly DependencyProperty SeparatorBrushProperty = DependencyProperty.Register(
        nameof(SeparatorBrush),
        typeof(Brush),
        typeof(SegmentPanel),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SeparatorOpacityProperty = DependencyProperty.Register(
        nameof(SeparatorOpacity),
        typeof(double),
        typeof(SegmentPanel),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public SegmentPanel()
    {
        AddHandler(Selector.SelectedEvent, new RoutedEventHandler(OnSelectionChanged), handledEventsToo: true);
        AddHandler(Selector.UnselectedEvent, new RoutedEventHandler(OnSelectionChanged), handledEventsToo: true);
    }

    public Brush? SeparatorBrush
    {
        get => (Brush?)GetValue(SeparatorBrushProperty);
        set => SetValue(SeparatorBrushProperty, value);
    }

    public double SeparatorOpacity
    {
        get => (double)GetValue(SeparatorOpacityProperty);
        set => SetValue(SeparatorOpacityProperty, value);
    }

    internal static double[] Widths(IReadOnlyList<double> natural, double available)
    {
        if (natural.Count == 0)
        {
            return [];
        }

        var widest = natural.Max();
        if (widest * natural.Count <= available)
        {
            return [.. natural.Select(_ => widest)];
        }

        var total = natural.Sum();
        if (total >= available)
        {
            return [.. natural.Select(width => width * available / total)];
        }

        var rest = available;
        var sharing = natural.Count;
        foreach (var width in natural.OrderDescending())
        {
            if (width <= rest / sharing)
            {
                break;
            }

            rest -= width;
            sharing--;
        }

        return [.. natural.Select(width => Math.Max(width, rest / sharing))];
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        }

        var height = InternalChildren.Cast<UIElement>()
            .Select(child => child.DesiredSize.Height)
            .DefaultIfEmpty()
            .Max();
        return new Size(Widths(NaturalWidths(), availableSize.Width).Sum(), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = 0d;
        var widths = Widths(NaturalWidths(), finalSize.Width);
        for (var index = 0; index < widths.Length; index++)
        {
            InternalChildren[index].Arrange(new Rect(left, 0, widths[index], finalSize.Height));
            left += widths[index];
        }

        return finalSize;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        base.OnRender(drawingContext);
        if (SeparatorBrush is not { } brush)
        {
            return;
        }

        drawingContext.PushOpacity(SeparatorOpacity);
        var widths = Widths(NaturalWidths(), ActualWidth);
        var left = 0d;
        for (var index = 1; index < widths.Length; index++)
        {
            left += widths[index - 1];
            if (IsSelected(index - 1) || IsSelected(index))
            {
                continue;
            }

            drawingContext.DrawRectangle(
                brush,
                null,
                new Rect(Math.Round(left), (ActualHeight - SeparatorHeight) / 2, 1, SeparatorHeight));
        }

        drawingContext.Pop();
    }

    private double[] NaturalWidths() =>
        [.. InternalChildren.Cast<UIElement>().Select(child => child.DesiredSize.Width)];

    private bool IsSelected(int index) => Selector.GetIsSelected(InternalChildren[index]);

    private void OnSelectionChanged(object sender, RoutedEventArgs e) => InvalidateVisual();
}
