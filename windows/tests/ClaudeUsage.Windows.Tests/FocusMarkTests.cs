using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Accessibility;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Whether somebody who uses the Tab key can see where they are.</summary>
public sealed class FocusMarkTests
{
    /// <summary>How far a ring may reach outside its control.</summary>
    private const int Reach = 3;

    /// <summary>The rounded corners of a ring may lie on the empty corners of its control.</summary>
    private const int Corner = 5;

    /// <summary>What WCAG asks of a focus mark.</summary>
    private const double LeastContrast = 3;

    private const string Mix = "breakdown-toggle";

    public static TheoryData<ThemeKind, AppearanceMode, bool, bool> Looks()
    {
        var data = new TheoryData<ThemeKind, AppearanceMode, bool, bool>();
        foreach (var isOpen in new[] { true, false })
        {
            foreach (var theme in Enum.GetValues<ThemeKind>())
            {
                data.Add(theme, AppearanceMode.Light, false, isOpen);
                data.Add(theme, AppearanceMode.Dark, false, isOpen);
            }

            data.Add(ThemeKind.Toss, AppearanceMode.Light, true, isOpen);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Looks))]
    public void TheMixButtonOfTheFlyoutGetsARing(
        ThemeKind theme,
        AppearanceMode appearance,
        bool highContrast,
        bool isOpen) => WpfTestHost.Run(() =>
    {
        using var host = OpenFlyout(new AppSettings
        {
            Theme = theme,
            Appearance = appearance,
            Language = AppLanguage.English,
            CodexVisible = false,
            CompanionEnabled = false,
            KeepFlyoutOpen = true,
        }, highContrast);
        if (isOpen)
        {
            _ = host.OpenBreakdown();
        }

        AssertRingAppears(host.Window, host.Find<Control>(Mix)!, Name("flyout", theme, appearance, highContrast, isOpen));
    });

    [Theory]
    [MemberData(nameof(Looks))]
    public void TheMixButtonOfTheWidgetGetsARing(
        ThemeKind theme,
        AppearanceMode appearance,
        bool highContrast,
        bool isOpen) => WpfTestHost.Run(() =>
    {
        var settings = WidgetViewFixture.CreateSettings(theme: theme, providers: UsageProvider.Claude);
        settings.Appearance = appearance;
        using var fixture = new WidgetViewFixture(settings);
        fixture.Host.ApplyTheme(settings, highContrast);
        if (isOpen)
        {
            fixture.Click(Mix);
        }

        TestKeyboard.Focus(fixture.Host.Window);
        AssertRingAppears(
            fixture.Host.Window,
            Assert.IsAssignableFrom<Control>(fixture.FindById(Mix)),
            Name("widget", theme, appearance, highContrast, isOpen));
    });

    [Fact]
    public void ARingAtTheEndOfTheFlyoutIsScrolledIntoView() => WpfTestHost.Run(() =>
    {
        using var host = OpenFlyout(new AppSettings { Language = AppLanguage.English, KeepFlyoutOpen = true });
        host.Settings.SetProviderVisible(UsageProvider.Gemini, visible: true);
        host.Store.Gemini = ProviderState<GeminiUsageData>.NeedsLogin;
        _ = host.OpenBreakdown();
        Assert.True(host.Scroll.ScrollableHeight > 0);
        var button = host.Find<Control>("gemini-connect-action")!;

        TabTo(host.Window, button);
        Draw(host.Window, "ring-flyout-gemini");

        AssertRingIsWhole(button, host.Scroll);
    });

    [Theory]
    [InlineData(BrowserSessionProvider.Claude)]
    [InlineData(BrowserSessionProvider.Gemini)]
    public void EveryRingOfTheConnectionFormIsWhole(BrowserSessionProvider provider) => ConnectUiThread.Run(async () =>
    {
        var settings = new AppSettings { Language = AppLanguage.Korean, Appearance = AppearanceMode.Light };
        var source = new FakeConnectionSource { OnDiscover = _ => [FirefoxStore] };
        var model = new BrowserConnectionModel(
            provider,
            source,
            new BrowserSessionImporter(source),
            (_, _, _, _) => Task.CompletedTask);
        await model.ReloadProfilesAsync();
        model.Manual = true;
        var form = new BrowserConnectionForm(model, settings, new BrowserConnectionFormActions(), _ => { });
        using var host = new WpfTestHost(settings, form);
        host.Window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(settings));
        host.Show();
        TestKeyboard.Focus(host.Window);
        var scroll = (ScrollViewer)form.FindName("ContentScroll");
        var ringed = new List<string>();

        for (var press = 0; press < 12; press++)
        {
            TestKeyboard.Press(host.Window, TestKeyboard.Tab);
            var control = Assert.IsAssignableFrom<Control>(Keyboard.FocusedElement);
            if (scroll.IsAncestorOf(control) && Ring(control) is not null)
            {
                Draw(host.Window, $"ring-form-{provider}-{press}");
                AssertRingIsWhole(control, scroll);
                ringed.Add(control.Name is { Length: > 0 } name ? name : AutomationProperties.GetAutomationId(control));
            }
        }

        Assert.Contains("ReloadProfilesButton", ringed);
        Assert.Contains("browser-open-login", ringed);
        Assert.Contains("HeaderSite", ringed);
    });

    [Theory]
    [InlineData(ThemeKind.Daangn, AppearanceMode.Light)]
    [InlineData(ThemeKind.Aura, AppearanceMode.Dark)]
    public void AControlOfTheHistoryHasOnlyOneFocusMark(
        ThemeKind theme,
        AppearanceMode appearance) => WpfTestHost.Run(() =>
    {
        using var history = new HistoryDashboardFixture();
        (history.Settings.Theme, history.Settings.Appearance) = (theme, appearance);
        history.RecordScreenshotSamples();
        using var viewModel = history.CreateViewModel();
        var window = new UsageHistoryDashboardWindow(viewModel, () => { })
        {
            Opacity = 0,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(history.Settings));
        window.Show();
        TestKeyboard.Focus(window);

        foreach (var expected in new[] { typeof(Button), typeof(ListBoxItem), typeof(ListBoxItem) })
        {
            TestKeyboard.Press(window, TestKeyboard.Tab);
            var control = Assert.IsAssignableFrom<Control>(Keyboard.FocusedElement);
            Draw(window, $"ring-history-{theme}-{AutomationProperties.GetName(control)}");

            Assert.IsType(expected, control);
            Assert.True(KeyboardFocusRing.GetIsShown(control), $"{control} shows no ring.");
            Assert.Null(AdornerLayer.GetAdornerLayer(control)?.GetAdorners(control));
        }

        window.Close();
    });

    private static FlyoutTestHost OpenFlyout(AppSettings settings, bool highContrast = false)
    {
        var host = new FlyoutTestHost(settings, highContrast);
        host.Window.Opacity = 0;
        host.Window.ShowNearNotificationArea();
        host.Settle();
        return host;
    }

    private static void TabTo(Window window, Control control)
    {
        for (var press = 0; press < 20 && !control.IsKeyboardFocused; press++)
        {
            TestKeyboard.Press(window, TestKeyboard.Tab);
        }

        Assert.True(control.IsKeyboardFocused, $"The Tab key does not reach {control}.");
    }

    private static Border? Ring(Control control) =>
        (control.Template.FindName("FocusRing", control) ?? control.Template.FindName("Focus", control)) as Border;

    /// <summary>Looks at the pixels: a closed ring outside the control, and no other mark on it.</summary>
    private static void AssertRingAppears(Window window, Control control, string name)
    {
        var root = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var before = WpfTestHost.Pixels(root, out var width);

        TabTo(window, control);

        var after = WpfTestHost.Pixels(root, out _);
        Draw(window, name);
        var inside = control.TransformToAncestor(root).TransformBounds(new Rect(control.RenderSize));
        var outside = Rect.Inflate(inside, Reach, Reach);
        var changed = after
            .Select((color, index) => (At: new Point((index % width) + 0.5, (index / width) + 0.5), color, index))
            .Where(pixel => pixel.color != before[pixel.index] && outside.Contains(pixel.At))
            .ToArray();
        var withoutCorners = new[] { Rect.Inflate(inside, -Corner, -1), Rect.Inflate(inside, -1, -Corner) };
        Assert.DoesNotContain(changed, pixel => withoutCorners.Any(part => part.Contains(pixel.At)));
        var clear = changed.Where(pixel => Contrast(pixel.color, before[pixel.index]) >= LeastContrast).ToArray();
        Assert.Contains(clear, pixel => pixel.At.X < inside.Left);
        Assert.Contains(clear, pixel => pixel.At.X > inside.Right);
        Assert.Contains(clear, pixel => pixel.At.Y < inside.Top);
        Assert.Contains(clear, pixel => pixel.At.Y > inside.Bottom);
        Assert.True(clear.Length > inside.Width + inside.Height, $"Only {clear.Length} pixels of the ring are clear.");
    }

    private static void AssertRingIsWhole(Control control, ScrollViewer scroll)
    {
        var ring = Assert.IsType<Border>(Ring(control));
        var view = WpfTestHost.Descendants<ScrollContentPresenter>(scroll).First();
        var bounds = ring.TransformToAncestor(view).TransformBounds(new Rect(ring.RenderSize));

        Assert.True(KeyboardFocusRing.GetIsShown(control), $"{control} shows no ring.");
        Assert.True(
            Rect.Inflate(new Rect(view.RenderSize), 0.1, 0.1).Contains(bounds),
            $"{control}: the ring {bounds} is outside of {view.RenderSize}.");
    }

    private static double Contrast(Color first, Color second)
    {
        var (one, other) = (Luminance(first), Luminance(second));
        return (Math.Max(one, other) + 0.05) / (Math.Min(one, other) + 0.05);

        static double Luminance(Color color) =>
            (0.2126 * color.ScR) + (0.7152 * color.ScG) + (0.0722 * color.ScB);
    }

    private static string Name(string surface, ThemeKind theme, AppearanceMode appearance, bool highContrast, bool isOpen) =>
        $"mix-{surface}-{theme}-{(highContrast ? "Contrast" : appearance)}-{(isOpen ? "open" : "closed")}";

    private static void Draw(Window window, string name) =>
        _ = ConnectRendering.Render((FrameworkElement)VisualTreeHelper.GetChild(window, 0), name);
}
