using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaudeUsage.Windows.Design;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>Own line drawings for the two symbols used on usage rows.</summary>
internal static class GaugeGlyphs
{
    private static readonly Geometry ChevronShape = Freeze("M 0,0 L 5,5 L 10,0");

    // A circle with three dividing lines from its centre.
    private static readonly Geometry PieShape = Freeze(
        "M 5,0.4 A 4.6,4.6 0 1 1 4.99,0.4 Z M 5,0.4 L 5,5 L 9.06,2.84 M 5,5 L 8.08,8.42");

    /// <summary>A bold chevron that points down, or up when <paramref name="pointsUp"/>.</summary>
    public static Path Chevron(double fontSize, MediaColor color, bool pointsUp) => new()
    {
        Data = ChevronShape,
        Width = fontSize,
        Height = fontSize * 0.56,
        Stretch = Stretch.Uniform,
        Stroke = color.ToBrush(),
        StrokeThickness = fontSize * 0.19,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
        RenderTransform = pointsUp ? new ScaleTransform(1, -1) : Transform.Identity,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static Path Pie(MediaColor color) => new()
    {
        Data = PieShape,
        Width = 10.5,
        Height = 10.5,
        Stretch = Stretch.Uniform,
        Stroke = color.ToBrush(),
        StrokeThickness = 1.2,
        StrokeLineJoin = PenLineJoin.Round,
        HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Geometry Freeze(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }
}
