using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using ClaudeUsage.Windows.ViewModels;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using FontFamily = System.Windows.Media.FontFamily;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The plot with its time and percent labels. The legend belongs to the window, because it wraps.
/// Sizes come from the macOS 1.8.0 capture of the same data.
/// </summary>
public sealed class UsageHistoryChart : FrameworkElement
{
    private const double PercentLabelWidth = 34;
    private const double TimeLabelHeight = 18;
    private const double LabelGap = 4.5;
    private const double TimeLabelCenter = 11;
    private const double LabelFontSize = 11;
    private const double LineWidth = 2;
    private const double TimeGridOpacity = 0.7;
    private const double GridDash = 3;

    /// <summary>Swift Charts' symbolSize(14) is an area, so the radius is about 2.1.</summary>
    private static readonly double PointRadius = Math.Sqrt(14 / Math.PI);

    private static readonly Typeface LabelTypeface = new(
        new FontFamily("Segoe UI Variable Text, Segoe UI"),
        FontStyles.Normal,
        FontWeights.Normal,
        FontStretches.Normal);

    /// <summary>With more points than this the line alone is easier to read.</summary>
    private const int PointLimit = 80;

    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series),
        typeof(IReadOnlyList<UsageHistoryChartSeries>),
        typeof(UsageHistoryChart),
        new FrameworkPropertyMetadata(
            Array.Empty<UsageHistoryChartSeries>(),
            FrameworkPropertyMetadataOptions.AffectsRender,
            OnSeriesChanged));

    public static readonly DependencyProperty RangeProperty = DependencyProperty.Register(
        nameof(Range),
        typeof(UsageHistoryRange),
        typeof(UsageHistoryChart),
        new FrameworkPropertyMetadata(
            UsageHistoryRange.Day,
            FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<UsageHistoryChartSeries> Series
    {
        get => (IReadOnlyList<UsageHistoryChartSeries>)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    /// <summary>The selected range. It decides whether the time axis shows times or dates.</summary>
    public UsageHistoryRange Range
    {
        get => (UsageHistoryRange)GetValue(RangeProperty);
        set => SetValue(RangeProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() =>
        new UsageHistoryChartAutomationPeer(this);

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        base.OnRender(drawingContext);
        if (ActualWidth <= PercentLabelWidth + 20 || ActualHeight <= TimeLabelHeight + 20)
        {
            return;
        }

        var frame = new Frame(
            new Rect(0, 0, ActualWidth - PercentLabelWidth, ActualHeight - TimeLabelHeight),
            ResourceBrush("DividerBrush", "#286B7684"),
            ResourceBrush("TertiaryTextBrush", "#FF8B95A1"),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        DrawPercentAxis(drawingContext, frame);

        var pointCount = Series.Sum(series => series.Points.Count);
        if (pointCount == 0)
        {
            return;
        }

        var start = Series.SelectMany(series => series.Points).Min(point => point.Timestamp);
        var end = Series.SelectMany(series => series.Points).Max(point => point.Timestamp);
        if (end <= start)
        {
            start = start.AddMinutes(-1);
            end = end.AddMinutes(1);
        }

        DrawTimeAxis(drawingContext, frame, start, end, Range);
        foreach (var series in Series)
        {
            DrawSeries(drawingContext, frame.Plot, series, start, end, pointCount < PointLimit);
        }
    }

    private static void DrawPercentAxis(DrawingContext context, Frame frame)
    {
        var plot = frame.Plot;
        foreach (var value in new[] { 0, 25, 50, 75, 100 })
        {
            var y = plot.Bottom - (value / 100d * plot.Height);
            var line = new Rect(plot.Left, y - (frame.Hairline / 2), plot.Width, frame.Hairline);
            context.PushGuidelineSet(new GuidelineSet(null, [line.Top, line.Bottom]));
            context.DrawRectangle(frame.Grid, null, line);
            context.Pop();

            var label = Label($"{value}%", frame);
            context.DrawText(label, new Point(plot.Right + LabelGap, y - (label.Height / 2)));
        }
    }

    private static void DrawTimeAxis(
        DrawingContext context,
        Frame frame,
        DateTimeOffset start,
        DateTimeOffset end,
        UsageHistoryRange range)
    {
        var plot = frame.Plot;
        var pen = new Pen(frame.Grid, frame.Hairline)
        {
            // Dash lengths are multiples of the line width.
            DashStyle = new DashStyle([GridDash / frame.Hairline, GridDash / frame.Hairline], 0),
            DashCap = PenLineCap.Flat,
        };
        pen.Freeze();
        foreach (var tick in UsageHistoryTimeAxis.Ticks(start, end))
        {
            var x = plot.Left + (Ratio(tick, start, end) * plot.Width);
            var half = frame.Hairline / 2;
            context.PushGuidelineSet(new GuidelineSet([x - half, x + half], null));
            context.PushOpacity(TimeGridOpacity);
            context.DrawLine(pen, new Point(x, plot.Top), new Point(x, plot.Bottom));
            context.Pop();
            context.Pop();
            DrawTimeLabel(context, frame, UsageHistoryTimeAxis.FormatLabel(tick.DateTime, range), x + LabelGap);
        }
    }

    /// <summary>A label stays inside the plot. One that does not fit ends in an ellipsis.</summary>
    private static void DrawTimeLabel(DrawingContext context, Frame frame, string text, double left)
    {
        var available = frame.Plot.Right - left;
        if (available < Label("…", frame).Width)
        {
            return;
        }

        var label = Label(text, frame);
        label.MaxLineCount = 1;
        label.Trimming = TextTrimming.CharacterEllipsis;
        label.MaxTextWidth = available;
        context.DrawText(label, new Point(left, frame.Plot.Bottom + TimeLabelCenter - (label.Height / 2)));
    }

    private static void DrawSeries(
        DrawingContext context,
        Rect plot,
        UsageHistoryChartSeries series,
        DateTimeOffset start,
        DateTimeOffset end,
        bool showPoints)
    {
        if (series.Points.Count == 0)
        {
            return;
        }

        var points = series.Points
            .OrderBy(point => point.Timestamp)
            .Select(point => new Point(
                plot.Left + (Ratio(point.Timestamp, start, end) * plot.Width),
                plot.Bottom - (Math.Clamp(point.Utilization, 0, 100) / 100 * plot.Height)))
            .ToArray();
        var geometry = new StreamGeometry();
        using (var geometryContext = geometry.Open())
        {
            geometryContext.BeginFigure(points[0], isFilled: false, isClosed: false);
            geometryContext.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        var pen = new Pen(series.Brush, LineWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        pen.Freeze();
        context.DrawGeometry(null, pen, geometry);
        if (!showPoints)
        {
            return;
        }

        foreach (var point in points)
        {
            context.DrawEllipse(series.Brush, null, point, PointRadius, PointRadius);
        }
    }

    private static double Ratio(DateTimeOffset at, DateTimeOffset start, DateTimeOffset end) =>
        (at - start) / (end - start);

    internal string BuildAutomationSummary(IReadOnlyList<UsageHistoryChartSeries>? series = null)
    {
        series ??= Series;
        var populated = series
            .Where(item => item.Points.Count > 0)
            .ToArray();
        if (populated.Length == 0)
        {
            return ResourceString("L.history_chart_accessibility_empty", "No usage samples.");
        }

        var details = populated.Select(item =>
        {
            var values = item.Points
                .Select(point => Math.Clamp(point.Utilization, 0, 100))
                .ToArray();
            var latest = item.Points
                .OrderBy(point => point.Timestamp)
                .Last()
                .Utilization;
            return string.Format(
                CultureInfo.CurrentCulture,
                ResourceString(
                    "L.history_chart_accessibility_series",
                    "{0}: {1} samples, latest {2:0.#}%, range {3:0.#}–{4:0.#}%."),
                item.Label,
                values.Length,
                Math.Clamp(latest, 0, 100),
                values.Min(),
                values.Max());
        });

        return string.Format(
            CultureInfo.CurrentCulture,
            ResourceString(
                "L.history_chart_accessibility_summary",
                "{0} series. {1}"),
            populated.Length,
            string.Join(" ", details));
    }

    private static void OnSeriesChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not UsageHistoryChart chart
            || FrameworkElementAutomationPeer.FromElement(chart) is not UsageHistoryChartAutomationPeer peer)
        {
            return;
        }

        peer.NotifySeriesChanged(
            args.OldValue as IReadOnlyList<UsageHistoryChartSeries>,
            args.NewValue as IReadOnlyList<UsageHistoryChartSeries>);
    }

    private Brush ResourceBrush(string key, string fallback) =>
        TryFindResource(key) as Brush ?? new SolidColorBrush((Color)ColorConverter.ConvertFromString(fallback));

    private string ResourceString(string key, string fallback) =>
        TryFindResource(key) as string ?? fallback;

    private static FormattedText Label(string value, Frame frame) => new(
        value,
        CultureInfo.CurrentUICulture,
        System.Windows.FlowDirection.LeftToRight,
        LabelTypeface,
        LabelFontSize,
        frame.Text,
        frame.PixelsPerDip);

    /// <summary>What every drawing step needs. Grid lines are one device pixel wide.</summary>
    private sealed record Frame(Rect Plot, Brush Grid, Brush Text, double PixelsPerDip)
    {
        public double Hairline => 1 / PixelsPerDip;
    }

    private sealed class UsageHistoryChartAutomationPeer(UsageHistoryChart owner)
        : FrameworkElementAutomationPeer(owner)
    {
        private UsageHistoryChart Chart => (UsageHistoryChart)Owner;

        protected override string GetClassNameCore() => nameof(UsageHistoryChart);

        protected override AutomationControlType GetAutomationControlTypeCore() =>
            AutomationControlType.Custom;

        protected override string GetNameCore()
        {
            var explicitName = base.GetNameCore();
            return string.IsNullOrWhiteSpace(explicitName)
                ? Chart.ResourceString("L.history_chart_title", "Usage history chart")
                : explicitName;
        }

        protected override string GetHelpTextCore()
        {
            var explicitHelpText = base.GetHelpTextCore();
            return string.IsNullOrWhiteSpace(explicitHelpText)
                ? Chart.BuildAutomationSummary()
                : explicitHelpText;
        }

        internal void NotifySeriesChanged(
            IReadOnlyList<UsageHistoryChartSeries>? oldSeries,
            IReadOnlyList<UsageHistoryChartSeries>? newSeries)
        {
            RaisePropertyChangedEvent(
                AutomationElementIdentifiers.HelpTextProperty,
                Chart.BuildAutomationSummary(oldSeries ?? Array.Empty<UsageHistoryChartSeries>()),
                Chart.BuildAutomationSummary(newSeries ?? Array.Empty<UsageHistoryChartSeries>()));
        }
    }
}
