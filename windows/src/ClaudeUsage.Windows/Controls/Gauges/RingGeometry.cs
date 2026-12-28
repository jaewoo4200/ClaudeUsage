using System.Windows;
using System.Windows.Media;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>Parts of a ring. Positions run from 0 to 1, clockwise from 12 o'clock.</summary>
internal static class RingGeometry
{
    private const double FullCircle = 0.9999;

    public static Geometry Sector(WpfPoint centre, double outerRadius, double innerRadius, double from, double to)
    {
        if (to - from >= FullCircle)
        {
            return Ring(centre, outerRadius, innerRadius);
        }

        var isLargeArc = to - from > 0.5;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(PointAt(centre, outerRadius, from), isFilled: true, isClosed: true);
            context.ArcTo(
                PointAt(centre, outerRadius, to),
                new WpfSize(outerRadius, outerRadius),
                0,
                isLargeArc,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: false);
            context.LineTo(PointAt(centre, innerRadius, to), isStroked: true, isSmoothJoin: false);
            context.ArcTo(
                PointAt(centre, innerRadius, from),
                new WpfSize(innerRadius, innerRadius),
                0,
                isLargeArc,
                SweepDirection.Counterclockwise,
                isStroked: true,
                isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    public static Geometry Ring(WpfPoint centre, double outerRadius, double innerRadius)
    {
        var geometry = new GeometryGroup { FillRule = FillRule.EvenOdd };
        geometry.Children.Add(new EllipseGeometry(centre, outerRadius, outerRadius));
        geometry.Children.Add(new EllipseGeometry(centre, innerRadius, innerRadius));
        geometry.Freeze();
        return geometry;
    }

    public static WpfPoint PointAt(WpfPoint centre, double radius, double position)
    {
        var angle = position * 2 * Math.PI;
        return new WpfPoint(centre.X + (radius * Math.Sin(angle)), centre.Y - (radius * Math.Cos(angle)));
    }
}
