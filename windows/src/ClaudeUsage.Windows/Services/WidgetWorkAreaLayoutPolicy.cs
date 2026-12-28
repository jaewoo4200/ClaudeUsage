using System.Drawing;

namespace ClaudeUsage.Windows.Services;

internal readonly record struct WidgetDefaultPlacement(int Left, int Top, bool UsesVerticalCascade);

/// <summary>The place of a window among the open ones. Hidden windows leave no gap.</summary>
internal readonly record struct WidgetWindowSlot(int Index, int Count)
{
    public static WidgetWindowSlot Only { get; } = new(0, 1);
}

/// <summary>Where widget windows go, in physical pixels of one monitor.</summary>
internal static class WidgetWorkAreaLayoutPolicy
{
    internal static double AvailableDip(int workAreaPixels, double dpiScale, int physicalMargin = 12)
    {
        var scale = double.IsFinite(dpiScale) && dpiScale > 0 ? dpiScale : 1;
        var margin = Math.Max(0, physicalMargin);
        return Math.Max(1, (workAreaPixels - (2d * margin)) / scale);
    }

    /// <summary>
    /// The first place of a window: at the top right, and further windows to the left of it. They
    /// go below each other instead when the monitor is too narrow for all of them.
    /// </summary>
    internal static WidgetDefaultPlacement ResolveDefaultPlacement(
        Rectangle workArea,
        int widgetWidth,
        int widgetHeight,
        int slotIndex,
        int physicalMargin = 12,
        int gap = 16,
        int slotCount = 2)
    {
        var width = Math.Max(1, widgetWidth);
        var height = Math.Max(1, widgetHeight);
        var slot = Math.Max(0, slotIndex);
        var slots = Math.Max(slot + 1, slotCount);
        var margin = Math.Max(0, physicalMargin);
        var spacing = Math.Max(0, gap);
        var usableWidth = Math.Max(0, workArea.Width - (2 * margin));
        var requiredHorizontalWidth = ((long)slots * width) + ((long)(slots - 1) * spacing);
        var useVerticalCascade = requiredHorizontalWidth > usableWidth;

        var desiredLeft = useVerticalCascade
            ? workArea.Right - width - margin
            : workArea.Right - width - margin - (slot * (width + spacing));
        var desiredTop = useVerticalCascade
            ? workArea.Top + margin + (slot * (height + spacing))
            : workArea.Top + margin;

        var place = Clamp(workArea, new Rectangle(desiredLeft, desiredTop, width, height), margin);
        return new WidgetDefaultPlacement(place.Left, place.Top, useVerticalCascade);
    }

    /// <summary>
    /// Moves a window into the work area without changing its size. The top left corner wins when
    /// it is too large.
    /// </summary>
    internal static Rectangle Clamp(Rectangle workArea, Rectangle window, int margin)
    {
        var minimumLeft = workArea.Left + margin;
        var minimumTop = workArea.Top + margin;
        var maximumLeft = Math.Max(minimumLeft, workArea.Right - window.Width - margin);
        var maximumTop = Math.Max(minimumTop, workArea.Bottom - window.Height - margin);
        return window with
        {
            X = Math.Clamp(window.Left, minimumLeft, maximumLeft),
            Y = Math.Clamp(window.Top, minimumTop, maximumTop),
        };
    }

    /// <summary>
    /// A dragged window stays where it was dropped, also across an edge, as long as
    /// <paramref name="minimumVisible"/> pixels of it can still be grabbed.
    /// </summary>
    internal static Rectangle KeepReachable(Rectangle workArea, Rectangle window, int minimumVisible)
    {
        var width = Math.Min(minimumVisible, window.Width);
        var height = Math.Min(minimumVisible, window.Height);
        return window with
        {
            X = Math.Clamp(window.Left, workArea.Left + width - window.Width, workArea.Right - width),
            Y = Math.Clamp(window.Top, workArea.Top + height - window.Height, workArea.Bottom - height),
        };
    }
}
