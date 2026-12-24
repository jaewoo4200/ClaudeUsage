using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

public sealed class FlyoutWindowTests
{
    private const uint ActivationMessage = 0x0006;
    private const uint ActivationOfAppMessage = 0x001C;

    [Theory]
    [InlineData(ThemeKind.Halo, 594)]
    [InlineData(ThemeKind.Aura, 594)]
    [InlineData(ThemeKind.Donut, 594)]
    [InlineData(ThemeKind.Daangn, 645)]
    [InlineData(ThemeKind.Toss, 645)]
    [InlineData(ThemeKind.Hybrid, 645)]
    public void TheDropdownHasTheSizeOfTheMacOne(ThemeKind theme, double height) => WpfTestHost.Run(() =>
    {
        foreach (var language in Enum.GetValues<AppLanguage>())
        {
            using var host = new FlyoutTestHost(WithCompanion(theme, language)).Show();

            Assert.Equal(360, host.Window.ActualWidth);
            Assert.Equal(height, host.Window.ActualHeight, tolerance: 1);
        }
    });

    [Theory]
    [InlineData(ProviderStatus.NeedsLogin)]
    [InlineData(ProviderStatus.Loading)]
    [InlineData(ProviderStatus.Reconnecting)]
    [InlineData(ProviderStatus.Error)]
    public void GeminiAloneFitsInEveryState(ProviderStatus status) => WpfTestHost.Run(() =>
    {
        foreach (var language in Enum.GetValues<AppLanguage>())
        {
            using var host = new FlyoutTestHost(new AppSettings
            {
                Language = language,
                GeminiVisible = true,
                ClaudeVisible = false,
                CodexVisible = false,
            });
            host.Store.Gemini = new ProviderState<GeminiUsageData>(status, Message: new LocalizedMessage("load_failed"));
            host.Show();

            Assert.InRange(host.Window.ActualHeight, 100, 660);
            Assert.Equal(0, host.Scroll.ScrollableHeight);
        }
    });

    [Fact]
    public void TheScrollBarLiesOverTheContentAndTheFooterStays() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(WithCompanion(ThemeKind.Daangn, AppLanguage.Korean)).Show();
        var scroll = host.Scroll;
        var bar = Assert.IsType<ScrollBar>(scroll.Template.FindName("PART_VerticalScrollBar", scroll));
        var presenter = Assert.IsType<ScrollContentPresenter>(
            scroll.Template.FindName("PART_ScrollContentPresenter", scroll));
        var footer = host.Named<Decorator>("FooterHost");
        var footerTop = footer.TranslatePoint(default, host.Window).Y;

        Assert.True(scroll.ScrollableHeight > 0);
        Assert.Equal(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
        Assert.Equal(5, bar.ActualWidth);
        Assert.Equal(scroll.ActualWidth, presenter.ActualWidth);
        Assert.Equal(Grid.GetColumn(presenter), Grid.GetColumn(bar));

        scroll.ScrollToBottom();
        host.Settle();

        Assert.Equal(scroll.ScrollableHeight, scroll.VerticalOffset);
        Assert.Equal(footerTop, footer.TranslatePoint(default, host.Window).Y);
        Assert.Equal(645, host.Window.ActualHeight, tolerance: 1);
    });

    [Fact]
    public void TheScrollThumbIsThinAndGetsSolidInHighContrast() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(WithCompanion(ThemeKind.Daangn, AppLanguage.English)).Show();
        var thumb = Assert.Single(WpfTestHost.Descendants<Thumb>(host.Scroll));
        var mark = Assert.IsType<Border>(thumb.Template.FindName("ThumbChrome", thumb));
        Assert.Equal(3, mark.ActualWidth);
        Assert.Equal(0.48, mark.Opacity);

        // The system decides about high contrast, so the test reads what the template would do.
        var highContrast = Assert.Single(thumb.Template.Triggers.OfType<DataTrigger>());
        Assert.Equal(
            [(FrameworkElement.WidthProperty, 5d), (FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2)), (UIElement.OpacityProperty, 1d)],
            highContrast.Setters.Cast<Setter>().Select(setter => (setter.Property, setter.Value)));
    });

    [Fact]
    public void ThePanelIsRoundedAndKeepsItsBorderOverTheScrollingContent() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        var chrome = host.Named<Border>("FlyoutChrome");

        Assert.Equal(new CornerRadius(8), chrome.CornerRadius);
        Assert.Equal(host.Window.FindResource("WindowBackgroundBrush"), chrome.Background);
        Assert.Equal(20, host.Window.ProviderSections.TranslatePoint(default, host.Window).X);
        Assert.Equal(318, host.Window.ProviderSections.ActualWidth);
    });

    [Fact]
    public void EscapeClosesTheFlyout() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();

        Press(host, Key.Escape);

        Assert.False(host.Window.IsVisible);
        Assert.Empty(host.Calls);
    });

    [Fact]
    public void KeysScrollWithoutAMouse() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(WithCompanion(ThemeKind.Daangn, AppLanguage.English)).Show();

        Press(host, Key.Down);
        var line = host.Scroll.VerticalOffset;
        Press(host, Key.PageDown);
        var page = host.Scroll.VerticalOffset;
        Press(host, Key.End);

        Assert.True(line > 0);
        Assert.True(page > line);
        Assert.Equal(host.Scroll.ScrollableHeight, host.Scroll.VerticalOffset);
        Press(host, Key.Home);
        Assert.Equal(0, host.Scroll.VerticalOffset);
    });

    [Fact]
    public void AClickElsewhereClosesTheFlyout() => WpfTestHost.Run(() =>
    {
        using var otherApp = new FlyoutTestHost().Show();
        LoseFocusTo(otherApp, 0);
        Assert.False(otherApp.Window.IsVisible);

        using var ownWindow = new FlyoutTestHost().Show();
        var settings = OffScreenWindow();
        settings.Show();
        LoseFocusTo(ownWindow, new WindowInteropHelper(settings).Handle);
        settings.Close();
        Assert.False(ownWindow.Window.IsVisible);

        using var appSwitch = new FlyoutTestHost().Show();
        _ = SendMessage(appSwitch.Handle, ActivationOfAppMessage, 0, 0);
        Assert.False(appSwitch.Window.IsVisible);
    });

    [Fact]
    public void ADialogOfTheFlyoutDoesNotCloseIt() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        var dialog = OffScreenWindow();
        dialog.Owner = host.Window;
        dialog.Show();

        LoseFocusTo(host, new WindowInteropHelper(dialog).Handle);
        Assert.True(host.Window.IsVisible);

        // The user looks something up in another program before answering.
        _ = SendMessage(host.Handle, ActivationOfAppMessage, 0, 0);
        Assert.True(host.Window.IsVisible);

        dialog.Close();
        LoseFocusTo(host, 0);
        Assert.False(host.Window.IsVisible);
    });

    [Fact]
    public void AMessageBoxOfTheFlyoutDoesNotCloseIt() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();

        // Windows disables the owner while a message box is open.
        _ = EnableWindow(host.Handle, enable: false);
        LoseFocusTo(host, 0);
        Assert.True(host.Window.IsVisible);

        _ = EnableWindow(host.Handle, enable: true);
        LoseFocusTo(host, 0);
        Assert.False(host.Window.IsVisible);
    });

    [Fact]
    public void KeepOpenBeatsLosingTheFocusButNotEscape() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(new AppSettings { KeepFlyoutOpen = true }).Show();

        LoseFocusTo(host, 0);
        Assert.True(host.Window.IsVisible);

        Press(host, Key.Escape);
        Assert.False(host.Window.IsVisible);
    });

    [Fact]
    public void OpeningTheTokenDetailsKeepsTheFlyoutOpen() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        var tokens = Assert.Single(WpfTestHost.Descendants<TodayTokensButton>(host.Window));

        host.Click(tokens);
        Assert.True(tokens.IsOpen);
        Assert.True(host.Window.IsVisible);

        host.Window.Hide();
        host.Settle();
        Assert.False(tokens.IsOpen);
    });

    [Fact]
    public void ASecondClickOnTheTrayIconClosesTheFlyout() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost();
        host.Window.Opacity = 0;

        host.Window.ToggleVisibility();
        Assert.True(host.Window.IsVisible);

        // Pressing the mouse on the taskbar takes the focus; releasing it reports the click.
        LoseFocusTo(host, 0);
        host.Window.ToggleVisibility();
        Assert.False(host.Window.IsVisible);

        Thread.Sleep(300);
        host.Window.ToggleVisibility();
        Assert.True(host.Window.IsVisible);

        host.Window.ToggleVisibility();
        Assert.False(host.Window.IsVisible);
    });

    [Fact]
    public void AGrowingPanelNeverMovesOrResizesTheOpenWindow() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(new AppSettings { Theme = ThemeKind.Halo, KeepFlyoutOpen = true });
        host.Window.Opacity = 0;
        host.Window.ShowNearNotificationArea();
        host.Settle();
        var before = Bounds(host.Handle);
        var panel = host.Named<Grid>("Panel");
        var height = panel.ActualHeight;
        var bottom = panel.TranslatePoint(new Point(0, height), host.Window).Y;

        _ = host.OpenBreakdown();

        Assert.True(panel.ActualHeight > height);
        Assert.Equal(bottom, panel.TranslatePoint(new Point(0, panel.ActualHeight), host.Window).Y);
        Assert.Equal(before, Bounds(host.Handle));
        Assert.Contains(
            System.Windows.Forms.Screen.AllScreens,
            screen => screen.WorkingArea.Contains(before));
    });

    [Theory]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Daangn)]
    public void EveryButtonCanBeReachedWithTheTabKey(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(WithCompanion(theme, AppLanguage.English)).Show();
        var buttons = WpfTestHost.Descendants<ButtonBase>(host.Window)
            .Where(button => button.IsVisible && button is not RepeatButton)
            .ToArray();

        // Claude's mix button and the seven buttons of the footer.
        Assert.Equal(8, buttons.Length);
        Assert.All(buttons, button => Assert.True(button.IsTabStop && button.Focusable && button.IsEnabled));
        Assert.All(buttons, button => Assert.False(string.IsNullOrWhiteSpace(
            System.Windows.Automation.AutomationProperties.GetName(button))));
    });

    [Fact]
    public void AClosedFlyoutReleasesItsSections() => WpfTestHost.Run(() =>
    {
        var host = new FlyoutTestHost().Show();
        var claude = host.Window.ProviderSections.Sections[0];
        var rows = claude.Metrics;
        Assert.True(rows.IsCountingDown);

        host.Window.CloseForExit();
        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;

        Assert.False(rows.IsCountingDown);
        Assert.Equal("Claude, Signed in", claude.AccessibleName);
        host.Dispose();
    });

    private static AppSettings WithCompanion(ThemeKind theme, AppLanguage language) => new()
    {
        Theme = theme,
        Language = language,
        Appearance = AppearanceMode.Light,
        CompanionEnabled = true,
    };

    private static Window OffScreenWindow() => new()
    {
        Width = 200,
        Height = 100,
        Left = -20_000,
        Top = -20_000,
        ShowActivated = false,
        ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static void Press(FlyoutTestHost host, Key key)
    {
        var source = PresentationSource.FromVisual(host.Window);
        Assert.NotNull(source);
        host.Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
        {
            RoutedEvent = Keyboard.KeyDownEvent,
        });
        host.Settle();
    }

    private static void LoseFocusTo(FlyoutTestHost host, nint window)
    {
        _ = SendMessage(host.Handle, ActivationMessage, 0, window);
        host.Settle();
    }

    private static System.Drawing.Rectangle Bounds(nint window)
    {
        Assert.True(GetWindowRect(window, out var edges));
        return System.Drawing.Rectangle.FromLTRB(edges.Left, edges.Top, edges.Right, edges.Bottom);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, nint longParameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(nint window, [MarshalAs(UnmanagedType.Bool)] bool enable);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out Edges bounds);

    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
