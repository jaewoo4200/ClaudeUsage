using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Companions;

internal static class CompanionGeometry
{
    // One corner of Apple's continuous rounded rectangle, in multiples of the corner radius: the
    // start on the first edge, then three cubic curves of two control points and an end point.
    private const double ContinuousReach = 1.52866498;

    private static readonly Point[] ContinuousCorner =
    [
        new(1.08849296, 0), new(0.86840694, 0), new(0.63149379, 0.07491139),
        new(0.37282383, 0.16905956), new(0.16905956, 0.37282383), new(0.07491139, 0.63149379),
        new(0, 0.86840694), new(0, 1.08849296), new(0, ContinuousReach),
    ];

    /// <summary>
    /// A rounded rectangle whose corners start to bend before the radius, like SwiftUI's
    /// <c>.continuous</c> style. A radius that is too large for the sides is reduced.
    /// </summary>
    public static Geometry ContinuousRectangle(Rect bounds, double radius)
    {
        var limited = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2 / ContinuousReach);
        return Build(context =>
        {
            context.BeginFigure(Corner(bounds, limited, 0, new Point(ContinuousReach, 0)), isFilled: true, isClosed: true);
            for (var corner = 0; corner < 4; corner++)
            {
                AddCorner(context, bounds, limited, corner);
            }
        });
    }

    public static Geometry Capsule(Rect bounds)
    {
        var radius = Math.Min(bounds.Width, bounds.Height) / 2;
        return Freeze(new RectangleGeometry(bounds, radius, radius));
    }

    public static Geometry Ellipse(Rect bounds) => Freeze(new EllipseGeometry(bounds));

    /// <summary>An open arc that starts at twelve o'clock and runs clockwise.</summary>
    public static Geometry Arc(Point center, double radius, double fraction)
    {
        if (fraction >= 1)
        {
            return Freeze(new EllipseGeometry(center, radius, radius));
        }

        var angle = fraction * 2 * Math.PI;
        var end = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
        return Build(context =>
        {
            context.BeginFigure(new Point(center.X, center.Y - radius), isFilled: false, isClosed: false);
            context.ArcTo(end, new Size(radius, radius), 0, fraction > 0.5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
        });
    }

    /// <summary>
    /// A rectangle that is tilted backwards about its horizontal axis and seen in perspective from
    /// a distance of its own width, as SwiftUI's <c>rotation3DEffect</c> does.
    /// </summary>
    public static Geometry TiltedRectangle(Point center, Size size, double radius, double degrees)
    {
        const int stepsPerCorner = 6;
        var angle = degrees * Math.PI / 180;
        var points = Enumerable.Range(0, 4 * (stepsPerCorner + 1)).Select(index =>
        {
            var corner = index / (stepsPerCorner + 1);
            var turn = (corner + (double)(index % (stepsPerCorner + 1)) / stepsPerCorner) * Math.PI / 2;
            var x = (corner is 0 or 3 ? 1 : -1) * (size.Width / 2 - radius) + radius * Math.Cos(turn);
            var y = (corner is 0 or 1 ? 1 : -1) * (size.Height / 2 - radius) + radius * Math.Sin(turn);
            var closeness = 1 - y * Math.Sin(angle) / size.Width;
            return new Point(center.X + x / closeness, center.Y + y * Math.Cos(angle) / closeness);
        }).ToArray();
        return Build(context =>
        {
            context.BeginFigure(points[0], isFilled: true, isClosed: true);
            context.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        });
    }

    private static void AddCorner(StreamGeometryContext context, Rect bounds, double radius, int corner)
    {
        // Every second corner is walked from its other edge, so the outline runs in one direction.
        var points = corner % 2 == 0 ? ContinuousCorner : Reversed;
        context.LineTo(
            Corner(bounds, radius, corner, corner % 2 == 0 ? new Point(ContinuousReach, 0) : new Point(0, ContinuousReach)),
            isStroked: true,
            isSmoothJoin: true);
        context.PolyBezierTo(
            points.Select(point => Corner(bounds, radius, corner, point)).ToArray(),
            isStroked: true,
            isSmoothJoin: true);
    }

    private static Point[] Reversed { get; } =
        [.. ContinuousCorner[..^1].Reverse(), new Point(ContinuousReach, 0)];

    // Corners in the order top left, bottom left, bottom right, top right.
    private static Point Corner(Rect bounds, double radius, int corner, Point offset) => new(
        corner is 0 or 1 ? bounds.Left + offset.X * radius : bounds.Right - offset.X * radius,
        corner is 0 or 3 ? bounds.Top + offset.Y * radius : bounds.Bottom - offset.Y * radius);

    private static Geometry Build(Action<StreamGeometryContext> draw)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            draw(context);
        }

        return Freeze(geometry);
    }

    private static Geometry Freeze(Geometry geometry)
    {
        geometry.Freeze();
        return geometry;
    }
}
