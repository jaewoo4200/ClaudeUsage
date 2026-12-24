using System.Windows;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Puts the rows of the overview into one or two equal columns, line by line from the left. A
/// collapsed row leaves no gap.
/// </summary>
internal sealed class WidgetSummaryPanel : System.Windows.Controls.Panel
{
    private const double RowSpacing = 4;
    private const double ColumnSpacing = 8;

    public int Columns { get; init; } = 1;

    protected override WpfSize MeasureOverride(WpfSize availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var rows = VisibleRows();
        foreach (var row in rows)
        {
            row.Measure(new WpfSize(ColumnWidth(width), WidgetSummaryRow.RowHeight));
        }

        var lines = (rows.Length + Columns - 1) / Columns;
        return new WpfSize(
            width,
            (lines * WidgetSummaryRow.RowHeight) + (Math.Max(0, lines - 1) * RowSpacing));
    }

    protected override WpfSize ArrangeOverride(WpfSize finalSize)
    {
        var width = ColumnWidth(finalSize.Width);
        var rows = VisibleRows();
        for (var index = 0; index < rows.Length; index++)
        {
            rows[index].Arrange(new Rect(
                index % Columns * (width + ColumnSpacing),
                index / Columns * (WidgetSummaryRow.RowHeight + RowSpacing),
                width,
                WidgetSummaryRow.RowHeight));
        }

        return finalSize;
    }

    private UIElement[] VisibleRows() =>
        [.. InternalChildren.Cast<UIElement>().Where(row => row.Visibility != Visibility.Collapsed)];

    private double ColumnWidth(double width) =>
        Math.Max(0, (width - ((Columns - 1) * ColumnSpacing)) / Columns);
}
