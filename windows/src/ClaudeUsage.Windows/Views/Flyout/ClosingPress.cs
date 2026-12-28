using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>
/// Recognises the click on the tray icon that has already closed the flyout. Pressing the mouse
/// there takes the focus away, which closes the flyout; releasing it then asks to toggle the
/// flyout, which would open it again.
/// </summary>
internal sealed partial class ClosingPress
{
    /// <summary>The tray reports the click a moment after the button went up.</summary>
    private static readonly TimeSpan ReportDelay = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(25);

    private readonly TimeProvider _time;
    private readonly Func<bool> _isMouseButtonDown;
    private readonly DispatcherTimer _timer;

    /// <summary>When the press was last noticed. Not a time of day, which the user can change.</summary>
    private long? _noticed;

    public ClosingPress(TimeProvider? time = null, Func<bool>? isMouseButtonDown = null)
    {
        _time = time ?? TimeProvider.System;
        _isMouseButtonDown = isMouseButtonDown ?? IsAnyMouseButtonDown;
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = CheckInterval };
        _timer.Tick += (_, _) => Follow();
    }

    /// <summary>True until the press that closed the flyout is over and reported.</summary>
    public bool IsGoingOn => _noticed is { } noticed && _time.GetElapsedTime(noticed) < ReportDelay;

    /// <summary>Call it when the flyout closes because it lost the focus.</summary>
    public void Begin()
    {
        _noticed = _time.GetTimestamp();
        if (_isMouseButtonDown())
        {
            _timer.Start();
        }
    }

    public void Stop() => _timer.Stop();

    /// <summary>A press can last any time, so it is followed until the button is up.</summary>
    internal void Follow()
    {
        if (_isMouseButtonDown())
        {
            _noticed = _time.GetTimestamp();
        }
        else
        {
            _timer.Stop();
        }
    }

    private static bool IsAnyMouseButtonDown()
    {
        const int leftButton = 1;
        const int rightButton = 2;

        // The highest bit is the current state. Windows swaps the buttons for left-handed users.
        return GetAsyncKeyState(leftButton) < 0 || GetAsyncKeyState(rightButton) < 0;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);
}
