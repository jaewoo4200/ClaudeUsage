using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>The recent course of the highest usage. Takes no space with fewer than two points.</summary>
internal sealed class CompanionSparkline : FrameworkElement
{
    private const double SmallestRange = 8;
    private const double LineWidth = 1.8;
    private const double HeightShare = 0.8;

    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points),
        typeof(IEnumerable<double>),
        typeof(CompanionSparkline),
        new FrameworkPropertyMetadata(null, OnPointsChanged));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(Brush),
        typeof(CompanionSparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private double[] _values = [];

    public CompanionSparkline()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
    }

    public IEnumerable<double>? Points
    {
        get => (IEnumerable<double>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>
    /// Spreads the values over the width. A change of less than eight points does not fill the
    /// height, so a quiet hour looks quiet.
    /// </summary>
    internal static IReadOnlyList<Point> Layout(IReadOnlyList<double> values, Size size)
    {
        if (values.Count < 2)
        {
            return [];
        }

        var minimum = values.Min();
        var range = Math.Max(SmallestRange, values.Max() - minimum);
        var bottomMargin = (1 - HeightShare) / 2;
        return
        [
            .. values.Select((value, index) => new Point(
                size.Width * index / (values.Count - 1),
                size.Height * (1 - (value - minimum) / range * HeightShare - bottomMargin))),
        ];
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var points = Layout(_values, RenderSize);
        if (points.Count < 2)
        {
            return;
        }

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], isFilled: false, isClosed: false);
            context.PolyLineTo([.. points.Skip(1)], isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        var pen = new Pen(Stroke, LineWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private static void OnPointsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var sparkline = (CompanionSparkline)sender;
        sparkline._values = ((IEnumerable<double>?)e.NewValue)?.Where(double.IsFinite).ToArray() ?? [];
        sparkline.Visibility = sparkline._values.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        sparkline.InvalidateVisual();
    }
}
