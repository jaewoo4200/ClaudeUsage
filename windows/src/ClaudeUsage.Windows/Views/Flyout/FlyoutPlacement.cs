using System.Drawing;

namespace ClaudeUsage.Windows.Views.Flyout;

public enum TaskbarEdge
{
    Bottom,
    Top,
    Left,
    Right,
}

/// <summary>Where the flyout belongs. Everything is in physical pixels except the scale.</summary>
/// <param name="Area">The part of the monitor without the taskbar, also when that hides itself.</param>
/// <param name="Edge">The side of the monitor with the taskbar.</param>
/// <param name="Anchor">The clicked place on the taskbar, or null for the end with the tray icons.</param>
/// <param name="Scale">Physical pixels per device-independent unit on that monitor.</param>
internal sealed record FlyoutSpot(Rectangle Area, TaskbarEdge Edge, System.Drawing.Point? Anchor, double Scale);

/// <summary>
/// The rules that put the flyout next to the tray icons. The window always gets the tallest height
/// the panel can reach and the panel sticks to the taskbar side of it, so a growing panel never
/// moves the window. The rest of the window is transparent and lets clicks through.
/// </summary>
internal static class FlyoutPlacement
{
    /// <summary>Distance to the edges of the usable area.</summary>
    public const double Margin = 12;

    /// <summary>How far the window reaches beyond the clicked icon.</summary>
    private const double Overhang = 24;

    private const double MinimumHeight = 240;

    /// <param name="reported">What the shell says about the main taskbar, or null when unknown.</param>
    public static TaskbarEdge ResolveEdge(Rectangle screen, Rectangle workArea, TaskbarEdge? reported)
    {
        if (workArea.Bottom < screen.Bottom)
        {
            return TaskbarEdge.Bottom;
        }

        if (workArea.Top > screen.Top)
        {
            return TaskbarEdge.Top;
        }

        if (workArea.Left > screen.Left)
        {
            return TaskbarEdge.Left;
        }

        return workArea.Right < screen.Right ? TaskbarEdge.Right : reported ?? TaskbarEdge.Bottom;
    }

    /// <summary>
    /// A taskbar that hides itself takes nothing from the work area although it covers its strip
    /// while the user clicks it.
    /// </summary>
    public static Rectangle UsableArea(
        Rectangle screen,
        Rectangle workArea,
        TaskbarEdge edge,
        int hiddenTaskbarThickness)
    {
        if (workArea != screen || hiddenTaskbarThickness <= 0)
        {
            return workArea;
        }

        return edge switch
        {
            TaskbarEdge.Top => Rectangle.FromLTRB(
                workArea.Left, workArea.Top + hiddenTaskbarThickness, workArea.Right, workArea.Bottom),
            TaskbarEdge.Left => Rectangle.FromLTRB(
                workArea.Left + hiddenTaskbarThickness, workArea.Top, workArea.Right, workArea.Bottom),
            TaskbarEdge.Right => Rectangle.FromLTRB(
                workArea.Left, workArea.Top, workArea.Right - hiddenTaskbarThickness, workArea.Bottom),
            _ => Rectangle.FromLTRB(
                workArea.Left, workArea.Top, workArea.Right, workArea.Bottom - hiddenTaskbarThickness),
        };
    }

    /// <summary>
    /// The pointer counts only while it is on the taskbar. The app also opens the flyout at its
    /// start and from notifications, when the pointer can be anywhere.
    /// </summary>
    public static System.Drawing.Point? ResolveAnchor(
        Rectangle screen,
        Rectangle area,
        System.Drawing.Point pointer) =>
        screen.Contains(pointer) && !area.Contains(pointer) ? pointer : null;

    /// <summary>Height of the window in device-independent units.</summary>
    /// <param name="wanted">The tallest the panel can become.</param>
    public static double ResolveHeight(FlyoutSpot spot, double wanted) =>
        Math.Max(MinimumHeight, Math.Min(wanted, (spot.Area.Height / spot.Scale) - (2 * Margin)));

    /// <summary>Top left corner of the window in physical pixels.</summary>
    /// <param name="size">The window in device-independent units.</param>
    public static System.Drawing.Point Place(FlyoutSpot spot, System.Windows.Size size)
    {
        var area = spot.Area;
        var width = ToPixels(size.Width, spot.Scale);
        var height = ToPixels(size.Height, spot.Scale);
        var margin = ToPixels(Margin, spot.Scale);
        var overhang = ToPixels(Overhang, spot.Scale);
        var anchor = spot.Anchor ?? new System.Drawing.Point(area.Right, area.Bottom);
        var (x, y) = spot.Edge switch
        {
            TaskbarEdge.Top => (anchor.X - width + overhang, area.Top),
            TaskbarEdge.Left => (area.Left, anchor.Y - height + overhang),
            TaskbarEdge.Right => (area.Right, anchor.Y - height + overhang),
            _ => (anchor.X - width + overhang, area.Bottom),
        };
        return new System.Drawing.Point(
            Clamp(x, area.Left + margin, area.Right - width - margin),
            Clamp(y, area.Top + margin, area.Bottom - height - margin));
    }

    /// <summary>A window that does not fit starts at the top left, where its content begins.</summary>
    private static int Clamp(int value, int minimum, int maximum) =>
        Math.Clamp(value, minimum, Math.Max(minimum, maximum));

    private static int ToPixels(double value, double scale) =>
        (int)Math.Round(value * scale, MidpointRounding.AwayFromZero);
}
