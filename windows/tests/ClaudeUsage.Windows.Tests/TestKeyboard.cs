using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Types into a window of the test. Keys arrive as window messages, because WPF remembers from them
/// that the keyboard was used last.
/// </summary>
internal static class TestKeyboard
{
    public const int Tab = 0x09;
    public const int Escape = 0x1B;

    private const uint KeyDownMessage = 0x0100;
    private const uint KeyUpMessage = 0x0101;

    public static void Press(Window window, int key)
    {
        var handle = new WindowInteropHelper(window).Handle;
        _ = SendMessage(handle, KeyDownMessage, key, 1);
        _ = SendMessage(handle, KeyUpMessage, key, 1);
        window.UpdateLayout();
        window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
    }

    /// <summary>Gives the keyboard to a window that was shown without taking the focus.</summary>
    public static void Focus(Window window) => _ = SetFocus(new WindowInteropHelper(window).Handle);

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint window);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, nint longParameter);
}
