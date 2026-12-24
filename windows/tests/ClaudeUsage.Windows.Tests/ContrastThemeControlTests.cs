using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;
using ClaudeUsage.Windows.Views.Flyout;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;

namespace ClaudeUsage.Windows.Tests;

/// <summary>What the buttons and pickers look like while a Windows contrast theme is on.</summary>
public sealed class ContrastThemeControlTests
{
    private const double ThinnestFace = 2;

    private static readonly AppSettings Settings = new()
    {
        Language = AppLanguage.English,
        Appearance = AppearanceMode.Light,
        Theme = ThemeKind.Daangn,
    };

    [Fact]
    public void ASignInButtonUnderThePointerIsHighlighted() => ConnectUiThread.Run(() =>
    {
        using var folder = new TemporaryFolder();
        var window = new ClaudeLoginWindow(new MemoryClaudeCookieStore(), Settings, UnusedImport());
        window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(Settings, highContrast: true));
        ConnectRendering.Layout((Grid)window.FindName("LoginSurface"));
        var button = (Button)window.FindName("ReloadButton");

        Hover(button);

        AssertHighlighted(button);
        AssertColour(SystemColors.HighlightTextColor, Assert.Single(WpfTestHost.Descendants<TextBlock>(button)).Foreground);
        window.Close();
    });

    [Fact]
    public void AStepperArrowUnderThePointerIsHighlighted() => ConnectUiThread.Run(() =>
    {
        var form = Form();
        ConnectRendering.Host(form, Settings, highContrast: true);
        var stepper = ConnectRendering.ById<ConnectionStepper>(form, "gemini-account-index");

        foreach (var button in WpfTestHost.Descendants<RepeatButton>(stepper))
        {
            var arrow = Assert.Single(WpfTestHost.Descendants<Path>(button));
            AssertColour(SystemColors.WindowTextColor, arrow.Stroke);

            Hover(button);

            AssertHighlighted(button);
            AssertColour(SystemColors.HighlightTextColor, arrow.Stroke);
        }
    });

    [Fact]
    public void AnIconButtonUnderThePointerIsHighlighted() => ConnectUiThread.Run(() =>
    {
        using var fixture = new SurfaceFixture(Settings);
        using var history = new HistoryDashboardFixture(AppLanguage.English);
        using var viewModel = history.CreateViewModel();
        var dashboard = new UsageHistoryDashboardWindow(viewModel, () => { });
        dashboard.Resources.MergedDictionaries.Add(ConnectRendering.Resources(Settings, highContrast: true));
        ConnectRendering.Layout((Grid)dashboard.FindName("HistorySurface"));
        var footer = new Button { Content = "Refresh" };
        footer.SetResourceReference(FrameworkElement.StyleProperty, "FlyoutIconButton");
        ConnectRendering.Host(footer, Settings, highContrast: true);

        foreach (var button in new[] { footer, (Button)dashboard.FindName("ClearHistoryButton") })
        {
            Hover(button);

            AssertHighlighted(button);
        }

        dashboard.Close();
    });

    [Fact]
    public void AButtonUnderThePointerKeepsItsUsualColoursWithoutAContrastTheme() => ConnectUiThread.Run(() =>
    {
        var form = Form();
        ConnectRendering.Host(form, Settings);
        var button = WpfTestHost.Descendants<RepeatButton>(
            ConnectRendering.ById<ConnectionStepper>(form, "gemini-account-index")).First();

        Hover(button);

        Assert.Same(form.FindResource("BorderBrush"), Face(button).Background);
        Assert.Same(form.FindResource("PrimaryTextBrush"), Assert.Single(WpfTestHost.Descendants<Path>(button)).Stroke);
    });

    [Fact]
    public void NoLabelLiesOnTheColourOfAGaugeTrack() => ConnectUiThread.Run(() =>
    {
        var form = Form();
        AssertNoTrackColour(ConnectRendering.Host(form, Settings, highContrast: true));

        using var history = new HistoryDashboardFixture(AppLanguage.English);
        using var viewModel = history.CreateViewModel();
        var prompt = new UpdatePromptWindow(Settings, "1.8.2", new AvailableUpdate(
            new ReleaseVersion(1, 9, 0), "windows-v1.9.0", new Uri("https://github.com/jaewoo4200/ClaudeUsage/releases")));
        foreach (var window in new Window[] { new UsageHistoryDashboardWindow(viewModel, () => { }), prompt })
        {
            window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(Settings, highContrast: true));
            var content = (FrameworkElement)window.Content;
            ConnectRendering.Layout(content);
            AssertNoTrackColour(content);
            window.Close();
        }
    });

    [Fact]
    public void ThePickersOfTheHistoryAreOutlined() => ConnectUiThread.Run(() =>
    {
        using var history = new HistoryDashboardFixture(AppLanguage.English);
        using var viewModel = history.CreateViewModel();
        foreach (var isContrast in new[] { true, false })
        {
            var window = new UsageHistoryDashboardWindow(viewModel, () => { });
            window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(Settings, isContrast));
            var surface = (Grid)window.FindName("HistorySurface");
            ConnectRendering.Layout(surface);
            var pickers = WpfTestHost.Descendants<System.Windows.Controls.ListBox>(surface).ToArray();
            Assert.NotEmpty(pickers);

            Assert.All(pickers, picker =>
            {
                var face = WpfTestHost.Descendants<Border>(picker).First();
                Assert.Equal(new Thickness(isContrast ? 1 : 0), face.BorderThickness);
                Assert.Equal(24, face.ActualHeight);
            });
            window.Close();
        }
    });

    private static BrowserConnectionForm Form()
    {
        var source = new FakeConnectionSource { OnDiscover = _ => [FirefoxStore] };
        var model = new BrowserConnectionModel(
            BrowserSessionProvider.Gemini,
            source,
            new BrowserSessionImporter(source),
            (_, _, _, _) => Task.CompletedTask);
        return new BrowserConnectionForm(model, Settings, new BrowserConnectionFormActions(), _ => { });
    }

    /// <summary>Puts the button in the state that the pointer gives it.</summary>
    private static void Hover(ButtonBase button)
    {
        var field = typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.NonPublic | BindingFlags.Static);
        button.SetValue(Assert.IsType<DependencyPropertyKey>(field?.GetValue(null)), true);
        button.UpdateLayout();
        Assert.True((bool)button.GetValue(UIElement.IsMouseOverProperty));
    }

    private static void AssertHighlighted(ButtonBase button)
    {
        AssertColour(SystemColors.HighlightColor, Face(button).Background);
        AssertColour(SystemColors.HighlightTextColor, button.Foreground);
    }

    private static Border Face(ButtonBase button) =>
        WpfTestHost.Descendants<Border>(button).First(border => border.Background is SolidColorBrush { Color.A: > 0 });

    private static void AssertColour(Color expected, Brush actual) =>
        Assert.Equal(expected, Assert.IsType<SolidColorBrush>(actual).Color);

    private static void AssertNoTrackColour(DependencyObject root) => Assert.DoesNotContain(
        WpfTestHost.Descendants<Border>(root),
        border => border.ActualHeight > ThinnestFace
            && border.Background is SolidColorBrush { Color: var color }
            && color == SystemColors.ControlDarkColor);
}
