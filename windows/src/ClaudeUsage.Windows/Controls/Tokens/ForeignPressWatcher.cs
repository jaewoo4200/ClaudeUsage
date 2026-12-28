using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Reports a mouse press on another program's window. A popup normally learns about one because
/// its host loses the foreground, but a widget never takes the foreground in the first place.
/// </summary>
internal sealed partial class ForeignPressWatcher
{
    private const int LeftButton = 0x01;
    private const int RightButton = 0x02;
    private const int MiddleButton = 0x04;

    private static readonly int[] Buttons = [LeftButton, RightButton, MiddleButton];
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    private readonly Action _onPress;
    private readonly DispatcherTimer _timer;

    public ForeignPressWatcher(Action onPress)
    {
        _onPress = onPress;
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = Interval };
        _timer.Tick += (_, _) => Check();
    }

    public void Start()
    {
        // Forgets the press that opened the popup.
        _ = WasAnyButtonPressed();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    private void Check()
    {
        if (WasAnyButtonPressed() && IsPointerOverAnotherProgram())
        {
            _onPress();
        }
    }

    // Every button is asked, because asking also clears its "pressed since last time" mark. That
    // mark catches a click that begins and ends between two checks.
    private static bool WasAnyButtonPressed() =>
        Buttons.Aggregate(false, (pressed, button) => GetAsyncKeyState(button) != 0 || pressed);

    private static bool IsPointerOverAnotherProgram()
    {
        if (!GetCursorPos(out var position) || WindowFromPoint(position) is var window && window == 0)
        {
            return false;
        }

        _ = GetWindowThreadProcessId(window, out var processId);
        return processId != (uint)Environment.ProcessId;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out ScreenPoint point);

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(ScreenPoint point);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct ScreenPoint
    {
        public readonly int X;
        public readonly int Y;
    }
}
