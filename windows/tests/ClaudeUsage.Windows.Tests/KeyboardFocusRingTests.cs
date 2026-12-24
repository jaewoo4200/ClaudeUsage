using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using ClaudeUsage.Windows.Accessibility;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Focus rings that a template draws itself. Keys arrive as window messages, because WPF remembers
/// from them that the keyboard was used last.
/// </summary>
public sealed class KeyboardFocusRingTests
{
    private const uint KeyDownMessage = 0x0100;
    private const uint KeyUpMessage = 0x0101;
    private const int TabKey = 0x09;

    [Fact]
    public void TheTabKeyShowsTheRingOnlyWhereTheFocusIs() => Run((host, first, second) =>
    {
        _ = first.Focus();
        PressTab(host);

        Assert.Same(second, Keyboard.FocusedElement);
        Assert.False(KeyboardFocusRing.GetIsShown(first));
        Assert.True(KeyboardFocusRing.GetIsShown(second));
        Assert.False(KeyboardFocusRing.GetIsShown((Panel)second.Parent));
    });

    [Fact]
    public void AMousePressShowsNoRing() => Run((host, first, second) =>
    {
        second.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = UIElement.MouseLeftButtonDownEvent,
        });

        Assert.True(second.IsKeyboardFocused);
        Assert.False(KeyboardFocusRing.GetIsShown(second));
    });

    [Fact]
    public void APageStaysWhereItIsWhenItsWindowGetsTheKeyboardBack() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Language = AppLanguage.English });
        using var host = new SettingsWindowHost(fixture);
        TestKeyboard.Focus(host.Window);
        TestKeyboard.Press(host.Window, TestKeyboard.Tab);
        TestKeyboard.Press(host.Window, TestKeyboard.Tab);
        var control = Assert.IsAssignableFrom<Control>(Keyboard.FocusedElement);
        host.Scroll.ScrollToEnd();
        host.Settle();
        var offset = host.Scroll.VerticalOffset;
        Assert.True(offset > 0);

        _ = SetFocus(0);
        Assert.Null(Keyboard.FocusedElement);
        TestKeyboard.Focus(host.Window);
        host.Settle();

        Assert.Same(control, Keyboard.FocusedElement);
        Assert.Equal(offset, host.Scroll.VerticalOffset);
    });

    private static void Run(Action<WpfTestHost, Button, Button> body) => WpfTestHost.Run(() =>
    {
        var (first, second) = (new Button { Content = "1" }, new Button { Content = "2" });
        _ = KeyboardFocusRing.GetIsShown(first);
        using var host = new WpfTestHost(
            new AppSettings(),
            new StackPanel { Children = { first, second } });
        host.Show();
        _ = SetFocus(new WindowInteropHelper(host.Window).Handle);
        host.Settle();
        body(host, first, second);
    });

    private static void PressTab(WpfTestHost host)
    {
        var window = new WindowInteropHelper(host.Window).Handle;
        foreach (var message in new[] { KeyDownMessage, KeyUpMessage })
        {
            Assert.True(PostMessage(window, message, TabKey, 0));
        }

        host.Settle();
    }

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint window);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}
