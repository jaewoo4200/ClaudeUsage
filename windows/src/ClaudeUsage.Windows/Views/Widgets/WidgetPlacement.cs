using System.Drawing;
using ClaudeUsage.Windows.Services;
using Forms = System.Windows.Forms;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Turns the size of a card into the bounds of its window, which also holds the shadow, on one
/// monitor and in physical pixels.
/// </summary>
internal sealed record WidgetPlacement(Rectangle WorkArea, double Scale)
{
    /// <summary>The room for the shadow on every side of the card, in device independent pixels.</summary>
    public const double ShadowInset = 12;

    /// <summary>The distance of a card from the edges of the work area.</summary>
    public const double CardMargin = 20;

    private const double GapBetweenCards = 16;
    private const double SmallestCardWidth = 240;
    private const double SmallestCardHeight = 180;

    /// <summary>What has to stay on the monitor of a card that was dropped across an edge.</summary>
    private const double SmallestReachablePart = 40;

    private int WindowMargin => Pixels(CardMargin - ShadowInset);

    /// <summary>The largest card that fits, for monitors that are too small.</summary>
    public WpfSize Limit => new(
        WidgetWorkAreaLayoutPolicy.AvailableDip(WorkArea.Width, Scale, Pixels(CardMargin)),
        WidgetWorkAreaLayoutPolicy.AvailableDip(WorkArea.Height, Scale, Pixels(CardMargin)));

    public static WidgetPlacement On(Forms.Screen screen) =>
        new(screen.WorkingArea, WidgetWindowNative.ScaleAt(Center(screen.Bounds)));

    /// <returns>
    /// Whole units and at least the smallest size, or null for a size that no layout can have.
    /// </returns>
    public static WpfSize? CardSize(WpfSize content) =>
        IsUsable(content.Width) && IsUsable(content.Height)
            ? new WpfSize(
                Math.Max(Math.Ceiling(content.Width), SmallestCardWidth),
                Math.Max(Math.Ceiling(content.Height), SmallestCardHeight))
            : null;

    /// <summary>The window for a card whose window has its top left corner at a position.</summary>
    public Rectangle WindowAt(int left, int top, WpfSize card) => new(
        left,
        top,
        Pixels(card.Width + (2 * ShadowInset)),
        Pixels(card.Height + (2 * ShadowInset)));

    /// <summary>The place of a window that was never moved.</summary>
    public Rectangle DefaultWindow(WpfSize card, WidgetWindowSlot slot)
    {
        var place = WidgetWorkAreaLayoutPolicy.ResolveDefaultPlacement(
            WorkArea,
            Pixels(card.Width),
            Pixels(card.Height),
            slot.Index,
            Pixels(CardMargin),
            Pixels(GapBetweenCards),
            slot.Count);
        return WindowAt(place.Left - Pixels(ShadowInset), place.Top - Pixels(ShadowInset), card);
    }

    public Rectangle Clamp(Rectangle window) =>
        WidgetWorkAreaLayoutPolicy.Clamp(WorkArea, window, WindowMargin);

    public Rectangle KeepReachable(Rectangle window) =>
        WidgetWorkAreaLayoutPolicy.KeepReachable(WorkArea, window, Pixels(SmallestReachablePart + ShadowInset));

    private int Pixels(double units) => (int)Math.Ceiling(Math.Round(units * Scale, 3));

    private static bool IsUsable(double length) => double.IsFinite(length) && length > 0;

    private static System.Drawing.Point Center(Rectangle area) =>
        new(area.Left + (area.Width / 2), area.Top + (area.Height / 2));
}
