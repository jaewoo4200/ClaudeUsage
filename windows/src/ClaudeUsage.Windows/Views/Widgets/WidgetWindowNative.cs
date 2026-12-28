using System.Drawing;
using System.Runtime.InteropServices;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>The Win32 calls of a widget window. All coordinates are physical pixels.</summary>
internal static partial class WidgetWindowNative
{
    public const int MouseActivateMessage = 0x0021;

    /// <summary>The answer that lets a click through without making the window active.</summary>
    public const int DoNotActivate = 3;

    private const int ExtendedStyleIndex = -20;
    private const int ToolWindowStyle = 0x00000080;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint NearestMonitor = 2;
    private const int EffectiveDpi = 0;
    private const double DefaultDpi = 96;

    public static Rectangle? BoundsOf(nint window) => GetWindowRect(window, out var bounds)
        ? Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom)
        : null;

    public static void SetBounds(nint window, Rectangle bounds) => _ = SetWindowPos(
        window, 0, bounds.Left, bounds.Top, bounds.Width, bounds.Height, NoZOrder | NoActivate);

    public static void MoveTo(nint window, int left, int top) =>
        _ = SetWindowPos(window, 0, left, top, 0, 0, NoSize | NoZOrder | NoActivate);

    /// <summary>In front of the other windows of its level, without giving it the focus.</summary>
    public static void BringForward(nint window) =>
        _ = SetWindowPos(window, 0, 0, 0, 0, 0, NoSize | NoMove | NoActivate);

    /// <summary>Keeps the window out of Alt+Tab, like a panel on macOS.</summary>
    public static void MakeToolWindow(nint window) => _ = SetWindowLong(
        window, ExtendedStyleIndex, GetWindowLong(window, ExtendedStyleIndex) | ToolWindowStyle);

    /// <summary>Pixels per device independent unit on the monitor that contains the point.</summary>
    public static double ScaleAt(System.Drawing.Point position)
    {
        var monitor = MonitorFromPoint(new NativePoint { X = position.X, Y = position.Y }, NearestMonitor);
        return GetDpiForMonitor(monitor, EffectiveDpi, out var dpi, out _) == 0 && dpi > 0 ? dpi / DefaultDpi : 1;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out NativeRect bounds);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(
        nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromPoint(NativePoint position, uint fallback);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(nint monitor, int kind, out uint horizontal, out uint vertical);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }
}
