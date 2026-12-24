using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>
/// Reports that the user turned to something outside the flyout. A window that belongs to the
/// flyout, such as a question about signing out, a file dialog or the token details, does not count.
/// </summary>
internal sealed partial class FlyoutFocusGuard
{
    private const int ActivationMessage = 0x0006;
    private const int ActivationOfAppMessage = 0x001C;
    private const int LowWord = 0xFFFF;
    private const uint OwnerOfWindow = 4;

    private readonly Window _flyout;
    private readonly Action _onFocusLeft;
    private nint _handle;

    /// <param name="onFocusLeft">Runs inside the message that takes the focus away.</param>
    public FlyoutFocusGuard(Window flyout, Action onFocusLeft)
    {
        _flyout = flyout ?? throw new ArgumentNullException(nameof(flyout));
        _onFocusLeft = onFocusLeft ?? throw new ArgumentNullException(nameof(onFocusLeft));
        flyout.SourceInitialized += (_, _) =>
        {
            _handle = new WindowInteropHelper(flyout).Handle;
            HwndSource.FromHwnd(_handle)?.AddHook(OnMessage);
        };
    }

    /// <summary>Windows disables the owner of a modal dialog. A dialog must not lose its owner.</summary>
    private bool HasOpenDialog =>
        !IsWindowEnabled(_handle) || _flyout.OwnedWindows.Cast<Window>().Any(window => window.IsVisible);

    private nint OnMessage(nint window, int message, nint parameter, nint other, ref bool handled)
    {
        var hasLeft = message switch
        {
            // The other window is null when it belongs to another program.
            ActivationMessage => (parameter & LowWord) == 0 && !BelongsToFlyout(other),
            ActivationOfAppMessage => parameter == 0,
            _ => false,
        };

        if (hasLeft && !HasOpenDialog)
        {
            _onFocusLeft();
        }

        return 0;
    }

    private bool BelongsToFlyout(nint window)
    {
        for (var owner = window; owner != 0; owner = GetWindow(owner, OwnerOfWindow))
        {
            if (owner == _handle)
            {
                return true;
            }
        }

        return false;
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint relation);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowEnabled(nint window);
}
