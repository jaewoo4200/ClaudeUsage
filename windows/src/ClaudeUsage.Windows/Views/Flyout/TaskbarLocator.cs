using System.Drawing;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>Asks Windows for the monitor and the taskbar the flyout belongs to.</summary>
internal static partial class TaskbarLocator
{
    private const uint GetTaskbarPosition = 5;
    private const uint NearestMonitor = 2;
    private const int EffectiveDpi = 0;
    private const double DefaultDpi = 96;

    public static System.Drawing.Point Pointer => Forms.Cursor.Position;

    /// <param name="pointer">Where the user clicked, in physical pixels.</param>
    public static FlyoutSpot Locate(System.Drawing.Point pointer)
    {
        var clicked = Forms.Screen.FromPoint(pointer);
        var spot = Describe(clicked, pointer);

        // Without a click on a taskbar the flyout opens where the tray icons are.
        return spot.Anchor is not null || clicked.Primary || Forms.Screen.PrimaryScreen is not { } main
            ? spot
            : Describe(main, pointer);
    }

    private static FlyoutSpot Describe(Forms.Screen screen, System.Drawing.Point pointer)
    {
        var (edge, thickness) = screen.Primary ? ReadMainTaskbar() : (null, 0);
        var resolved = FlyoutPlacement.ResolveEdge(screen.Bounds, screen.WorkingArea, edge);
        var area = FlyoutPlacement.UsableArea(screen.Bounds, screen.WorkingArea, resolved, thickness);
        return new FlyoutSpot(
            area,
            resolved,
            FlyoutPlacement.ResolveAnchor(screen.Bounds, area, pointer),
            ScaleOf(screen));
    }

    private static (TaskbarEdge? Edge, int Thickness) ReadMainTaskbar()
    {
        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>() };
        if (SHAppBarMessage(GetTaskbarPosition, ref data) == 0)
        {
            return (null, 0);
        }

        var (width, height) = (data.Right - data.Left, data.Bottom - data.Top);
        return data.Edge switch
        {
            0 => (TaskbarEdge.Left, width),
            1 => (TaskbarEdge.Top, height),
            2 => (TaskbarEdge.Right, width),
            _ => (TaskbarEdge.Bottom, height),
        };
    }

    private static double ScaleOf(Forms.Screen screen)
    {
        var center = new ScreenPoint
        {
            X = screen.Bounds.Left + (screen.Bounds.Width / 2),
            Y = screen.Bounds.Top + (screen.Bounds.Height / 2),
        };
        return GetDpiForMonitor(MonitorFromPoint(center, NearestMonitor), EffectiveDpi, out var dpi, out _) == 0
            ? dpi / DefaultDpi
            : 1;
    }

    [LibraryImport("shell32.dll")]
    private static partial nuint SHAppBarMessage(uint message, ref AppBarData data);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromPoint(ScreenPoint point, uint flags);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint CallbackMessage;
        public uint Edge;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public nint Parameter;
    }
}
