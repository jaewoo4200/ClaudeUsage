using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Reports a mouse press outside a popup. A widget never becomes the active window, so Windows
/// does not tell its popups about clicks elsewhere. The hook looks only at the position of a
/// press, passes every event on, and exists only until it is disposed.
/// </summary>
internal sealed class OutsideClickWatcher : IDisposable
{
    private const int LowLevelMouseHook = 14;
    private const int LeftButtonDown = 0x0201;
    private const int RightButtonDown = 0x0204;
    private const int MiddleButtonDown = 0x0207;

    private readonly Func<int, int, bool> _isInside;
    private readonly Action _onOutside;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    // Windows calls this delegate, so it must live as long as the hook.
    private readonly HookProcedure _procedure;
    private nint _hook;

    /// <param name="isInside">Decides about a position in physical screen pixels.</param>
    /// <param name="onOutside">Runs later on this thread, not inside the hook.</param>
    internal OutsideClickWatcher(Func<int, int, bool> isInside, Action onOutside)
    {
        _isInside = isInside ?? throw new ArgumentNullException(nameof(isInside));
        _onOutside = onOutside ?? throw new ArgumentNullException(nameof(onOutside));
        _procedure = OnMouse;
        _hook = SetWindowsHookEx(LowLevelMouseHook, _procedure, GetModuleHandle(null), 0);
    }

    /// <summary>False when Windows refused the hook. The popup then closes in its other ways only.</summary>
    internal bool IsActive => _hook != 0;

    public void Dispose()
    {
        if (_hook != 0)
        {
            UnhookWindowsHookEx(_hook);
            _hook = 0;
        }
    }

    internal void HandlePress(int x, int y)
    {
        if (!_isInside(x, y))
        {
            _ = _dispatcher.BeginInvoke(_onOutside);
        }
    }

    private nint OnMouse(int code, nint message, nint data)
    {
        if (code >= 0 && message is LeftButtonDown or RightButtonDown or MiddleButtonDown)
        {
            var position = Marshal.PtrToStructure<ScreenPoint>(data);
            HandlePress(position.X, position.Y);
        }

        return CallNextHookEx(_hook, code, message, data);
    }

    private delegate nint HookProcedure(int code, nint message, nint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int hookType, HookProcedure procedure, nint module, uint thread);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? name);
}
