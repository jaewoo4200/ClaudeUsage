using System.Runtime.InteropServices;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// A test that presses a button with the mouse. WPF needs the pointer for that, and Windows has none
/// in a disconnected remote session.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class MouseFactAttribute : FactAttribute
{
    public MouseFactAttribute()
    {
        if (!GetCursorPos(out _))
        {
            Skip = "Windows has no mouse pointer in this session.";
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Position position);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Position(int X, int Y);
}
