using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Own line drawings for the marks of the widgets. They follow the theme through a resource key and
/// carry no text, so the button or row around them needs an accessible name.
/// </summary>
internal static class WidgetGlyphs
{
    // The marks of the overview share one 14 x 14 grid, so that their lines are equally strong.
    private const double OverviewSize = 14;
    private const double OverviewStroke = 1.2;

    private static readonly Geometry MinusShape = Freeze("M 0.7,0.7 H 7.3");
    private static readonly Geometry ChevronShape = Freeze("M 5.5,1 L 1,5.5 L 5.5,10");
    private static readonly Geometry PinShape = Freeze(
        "M 2.6,0.6 H 6.8 A 0.6,0.6 0 0 1 6.8,1.8 H 6.4 L 6.7,5 C 8,5.6 8.8,6.5 8.8,7.6 H 0.6 "
        + "C 0.6,6.5 1.4,5.6 2.7,5 L 3,1.8 H 2.6 A 0.6,0.6 0 0 1 2.6,0.6 Z M 4.7,7.6 V 12");

    // A dial with its needle and three marks.
    private static readonly Geometry GaugeShape = Freeze(
        "M 7,2.2 A 4.8,4.8 0 1 1 6.99,2.2 Z M 7,8.6 L 8.3,5.4 M 4.5,7.4 H 4.51 M 5.3,5.2 H 5.31 M 9.5,7.4 H 9.51");

    // A clock whose rim is an arrow that runs back.
    private static readonly Geometry ClockResetShape = Freeze(
        "M 2.9,5.6 A 4.6,4.6 0 1 1 2.7,8.3 M 1.6,3.9 L 2.7,6 L 4.9,5.3 M 7.2,4.6 V 7.3 L 9,8.4");

    private static readonly Geometry TicketShape = Freeze(
        "M 1.8,4 H 12.2 V 5.8 A 1.25,1.25 0 0 0 12.2,8.3 V 10 H 1.8 V 8.3 A 1.25,1.25 0 0 0 1.8,5.8 Z "
        + "M 8.7,5.4 V 5.9 M 8.7,8.1 V 8.6");

    private static readonly Geometry TrendShape = Freeze(
        "M 1.9,2.6 V 11.6 H 12 M 3.9,8.7 L 6,6.4 L 7.8,7.8 L 10.9,4.6 M 8.8,4.4 L 11.1,4.4 L 11.1,6.7");

    public static Path Minus(string brush) => Line(MinusShape, brush, 1.4);

    /// <summary>A heavy chevron for the page buttons.</summary>
    public static Path Chevron(string brush, bool pointsRight)
    {
        var glyph = Line(ChevronShape, brush, 2.1);
        glyph.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        glyph.RenderTransform = pointsRight ? new ScaleTransform(-1, 1) : Transform.Identity;
        return glyph;
    }

    /// <summary>The small bold chevron in front of a title that opens and closes something.</summary>
    public static Path Disclosure(string brush, bool isOpen)
    {
        var glyph = Line(ChevronShape, brush, 1.4);
        glyph.Width = 4.4;
        glyph.Height = 7.4;
        glyph.Stretch = Stretch.Uniform;
        glyph.LayoutTransform = new RotateTransform(isOpen ? -90 : 180);
        return glyph;
    }

    public static Path Pin(string brush, bool isFilled)
    {
        var glyph = Line(PinShape, brush, 1.1);
        if (isFilled)
        {
            glyph.SetResourceReference(Shape.FillProperty, brush);
        }

        return glyph;
    }

    public static Path Gauge(string brush) => Overview(GaugeShape, brush);

    public static Path ClockReset(string brush) => Overview(ClockResetShape, brush);

    public static Path Ticket(string brush) => Overview(TicketShape, brush);

    public static Path Trend(string brush) => Overview(TrendShape, brush);

    private static Path Overview(Geometry shape, string brush)
    {
        var glyph = Line(shape, brush, OverviewStroke);
        glyph.Width = OverviewSize;
        glyph.Height = OverviewSize;
        return glyph;
    }

    private static Path Line(Geometry shape, string brush, double thickness)
    {
        var glyph = new Path
        {
            Data = shape,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Focusable = false,
        };
        glyph.SetResourceReference(Shape.StrokeProperty, brush);
        return glyph;
    }

    private static Geometry Freeze(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }
}
