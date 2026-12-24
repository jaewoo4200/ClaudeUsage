namespace ClaudeUsage.Windows.Design;

/// <summary>Where usage rows are shown: the flyout or the narrower widget panels.</summary>
public enum MetricDensity
{
    Regular,
    Compact,
}

/// <summary>
/// Row sizes, ported from the macOS <c>GaugeStyle</c>. Halo and aura rows are exactly as tall as
/// donut rows, so changing between those themes never resizes a window.
/// </summary>
public sealed record GaugeStyle
{
    /// <summary>The flyout content is 320 wide with 2 left for the scroll bar.</summary>
    public const double DropdownWidth = 318;

    /// <summary>One provider column of the 240 wide widget.</summary>
    public const double WidgetWidth = 204;

    // Text widths divided by capital height. macOS measures its own fonts at run time; these are
    // the results, so the columns stay where macOS puts them although the digits are Arial Bold.
    internal const double PercentWidthPerCap = 3.14;
    internal const double ShortTimerWidthPerCap = 4.154;
    internal const double LongestTimerWidthPerCap = 4.884;

    private const double BarPaddingPerHeight = 0.48;
    private const double RoundingAllowance = 0.1;
    private const double TabularDigitAllowance = 0.63;
    private const double MinimumGap = 8;
    private const double MinimumPercentCap = 8;

    private GaugeStyle(double width, bool isWidget)
    {
        Width = width;
        IsWidget = isWidget;
    }

    public static GaugeStyle Dropdown { get; } = new(DropdownWidth, isWidget: false);

    public static GaugeStyle Widget(double width) => new(width, isWidget: true);

    public static GaugeStyle For(MetricDensity density, double width) =>
        new(width, density == MetricDensity.Compact);

    public double Width { get; }

    public bool IsWidget { get; }

    public double DonutDiameter => IsWidget ? 44 : 52;

    public double DonutTimerCap => IsWidget ? 12 : 22;

    public double DonutLabelSize => IsWidget ? 11 : 13;

    public double DonutMetaGap => IsWidget ? 6 : 12;

    public double RowSpacing => IsWidget ? 8 : 14;

    /// <summary>Smallest label line of a donut row; the Mix button fits inside it.</summary>
    public double DonutLabelHeight => IsWidget ? 16 : 20;

    public double BarLabelSize => IsWidget ? 10.5 : 12;

    public double BarLabelHeight => IsWidget ? 16 : 14;

    public double BarLabelGap => IsWidget ? 4 : 2;

    public double BarCornerRadius => IsWidget ? 6 : 8;

    /// <summary>Between the parts of one row: label and timer, or row and legend.</summary>
    public double InnerSpacing => IsWidget ? 4 : 6;

    public double BarHeight =>
        Math.Min(DonutDiameter - BarLabelHeight - BarLabelGap, MaxBarHeight(Width));

    /// <summary>Capital height of the percent digits. "100%" always fits the column.</summary>
    public double PercentCap
    {
        get
        {
            var timerWidth = DonutTimerCap * (LongestTimerWidthPerCap + TabularDigitAllowance);
            var available = Width - timerWidth - DonutMetaGap - MinimumGap - DonutDiameter - MinimumGap;
            return Math.Max(MinimumPercentCap, Math.Min(DonutDiameter, available / PercentWidthPerCap));
        }
    }

    public double PercentColumnWidth => Math.Ceiling(PercentCap * PercentWidthPerCap) + 2;

    /// <summary>
    /// The tallest bar in which the widest remaining time and "100%" stay apart. Every part of the
    /// width except the gap grows with the height.
    /// </summary>
    public static double MaxBarHeight(double width) =>
        Math.Floor((width - MinimumGap)
            / (BarPaddingPerHeight + ShortTimerWidthPerCap + RoundingAllowance + PercentWidthPerCap));
}
