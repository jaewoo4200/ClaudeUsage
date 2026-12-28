using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Who has the focus in the flyout and when that is visible. Keys arrive as window messages, because
/// WPF remembers from them that the keyboard was used last. Windows finds the target of a mouse
/// message by itself, which fails for an invisible window, so a mouse press is raised as an event.
/// </summary>
public sealed class FlyoutFocusTests
{
    private const uint KeyDownMessage = 0x0100;
    private const uint KeyUpMessage = 0x0101;
    private const int TabKey = 0x09;
    private const int EscapeKey = 0x1B;
    private const string Refresh = "flyout-refresh-button";

    [Theory]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Daangn)]
    public void AMouseClickLeavesNoRingAroundTheButton(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        using var host = Opened(theme);
        foreach (var button in Buttons(host))
        {
            var before = Look(button);

            PressWithTheMouse(host, button);

            Assert.True(button.IsKeyboardFocused);
            Assert.Equal(SystemParameters.KeyboardCues, HasRing(button));
            Assert.Equal(before, Look(button));
        }

        AssertDrawn(host, $"focus-{theme}-mouse");
    });

    [Theory]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Daangn)]
    public void TheTabKeyShowsARingInsideEachButton(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        using var host = Opened(theme);
        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        host.Settle();
        var buttons = Buttons(host);

        foreach (var button in buttons)
        {
            PressKey(host, TabKey);

            Assert.Same(button, Keyboard.FocusedElement);
            var ring = Assert.Single(WpfTestHost.Descendants<Border>(Ring(button)!));
            Assert.Equal(new Size(button.ActualWidth, button.ActualHeight), ring.RenderSize);
            Assert.Equal(new Thickness(1), ring.BorderThickness);
            Assert.Equal(
                host.Window.FindResource(button.Name == "ActionButton" ? "PrimaryTextBrush" : "AccentBrush"),
                ring.BorderBrush);
            AssertDrawn(host, $"focus-{theme}-keyboard-{Array.IndexOf(buttons, button)}");
        }

        Assert.True(buttons.Length > 5);
    });

    [Fact]
    public void EachOpeningStartsWithoutAChosenButton() => WpfTestHost.Run(() =>
    {
        using var host = Opened(ThemeKind.Halo);
        PressWithTheMouse(host, host.Find<Button>(Refresh)!);
        Assert.Same(host.Find<Button>(Refresh), Keyboard.FocusedElement);

        PressKey(host, EscapeKey);
        Assert.False(host.Window.IsVisible);
        host.Window.ShowNearNotificationArea();
        host.Settle();

        Assert.Same(host.Window, Keyboard.FocusedElement);
        Assert.Null(FocusManager.GetFocusedElement(host.Window));

        PressKey(host, TabKey);
        Assert.Same(Buttons(host)[0], Keyboard.FocusedElement);

        // The keys still belong to the flyout.
        PressKey(host, EscapeKey);
        Assert.False(host.Window.IsVisible);
    });

    /// <summary>One provider without a mix, so every button is one of the flyout itself.</summary>
    private static FlyoutTestHost Opened(ThemeKind theme)
    {
        var host = new FlyoutTestHost(new AppSettings
        {
            Theme = theme,
            Language = AppLanguage.English,
            Appearance = AppearanceMode.Light,
            CodexVisible = false,
            CompanionEnabled = false,
            KeepFlyoutOpen = true,
        });
        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Failed(new LocalizedMessage("load_failed"));
        host.Window.Opacity = 0;
        host.Window.ShowNearNotificationArea();
        host.Settle();
        return host;
    }

    private static ButtonBase[] Buttons(FlyoutTestHost host) =>
        [.. WpfTestHost.Descendants<ButtonBase>(host.Window).Where(button => button.IsVisible && button is not RepeatButton)];

    /// <summary>Draws the window with the layer that holds the focus marks. The window itself is transparent here.</summary>
    private static void AssertDrawn(FlyoutTestHost host, string name) => Assert.True(
        ConnectRendering.Render(Assert.IsType<FrameworkElement>(VisualTreeHelper.GetChild(host.Window, 0), exactMatch: false), name) > 1_000);

    private static bool HasRing(UIElement element) => Ring(element) is not null;

    /// <summary>WPF draws the focus mark in a layer above the content.</summary>
    private static Adorner? Ring(UIElement element) =>
        AdornerLayer.GetAdornerLayer(element)?.GetAdorners(element)?.Single();

    private static (string? Border, string? Background) Look(ButtonBase button)
    {
        var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
        return (chrome.BorderBrush?.ToString(), chrome.Background?.ToString());
    }

    private static void PressWithTheMouse(FlyoutTestHost host, ButtonBase button)
    {
        foreach (var routedEvent in new[] { UIElement.MouseLeftButtonDownEvent, UIElement.MouseLeftButtonUpEvent })
        {
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });
        }

        host.Settle();
    }

    private static void PressKey(FlyoutTestHost host, int key)
    {
        _ = SendMessage(host.Handle, KeyDownMessage, key, 1);
        _ = SendMessage(host.Handle, KeyUpMessage, key, 1);
        host.Settle();
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, nint longParameter);
}
