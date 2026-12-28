using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Widgets;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

public sealed class WidgetViewTests
{
    [Fact]
    public void NewReadingsChangeTheExistingParts() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal));
        var layout = fixture.Layout;
        var rows = fixture.Find<UsageMetricRow>().ToArray();

        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: 91));
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();

        Assert.Same(layout, fixture.Layout);
        Assert.Equal(rows, fixture.Find<UsageMetricRow>());
        Assert.Equal("91", rows[0].Row.PercentText);
        Assert.Equal("9%", fixture.Find<WidgetSummaryView>().Single().HeadroomText);
    });

    [Fact]
    public void ARefreshKeepsTheLimitsOnScreen() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        var usage = fixture.Store.Claude.Usage;

        fixture.Store.Claude = new ProviderState<ClaudeAccountSnapshot>(ProviderStatus.Loading, usage);
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();

        Assert.True(fixture.Sections.First().Rows?.HasRows);
        Assert.Null(fixture.FindById("widget-status-claude"));
    });

    [Fact]
    public void TheMessageMakesRoomForTheLimitsAndBack() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(hasReadings: false);
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();
        Assert.Equal("Please sign in from the tray", Text(fixture, "widget-status-claude"));

        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude());
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();
        Assert.Null(fixture.FindById("widget-status-claude"));
        Assert.True(fixture.Sections.First().Rows?.HasRows);

        fixture.Store.Claude = new ProviderState<ClaudeAccountSnapshot>(ProviderStatus.Error);
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();
        Assert.Equal(L10n.T("load_failed", AppLanguage.English), Text(fixture, "widget-status-claude"));
        Assert.Null(fixture.Sections.First().Rows);
    });

    [Fact]
    public void LoadingShowsASpinner() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(hasReadings: false);
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();

        var spinner = fixture.Find<ConnectionSpinner>().First();

        Assert.True(spinner.IsVisible);
        Assert.Equal(16, spinner.ActualHeight);
    });

    [Fact]
    public void TextsFollowTheLanguage() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(hasReadings: false);
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        fixture.Store.NotifyChanged();

        fixture.Settings.Language = AppLanguage.Korean;
        fixture.Host.ApplyTheme(fixture.Settings);

        Assert.Equal("트레이에서 로그인해 주세요", Text(fixture, "widget-status-claude"));
        Assert.Equal(
            L10n.T("widget_hide_this", AppLanguage.Korean),
            fixture.FindById("widget-hide")?.ToolTip);
    });

    [Fact]
    public void HoveringTheWeeklyRowOpensTheMixUntilThePointerIsAwayForAMoment() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        var height = fixture.Layout.ActualHeight;

        fixture.Raise(WeeklyRow(fixture), Mouse.MouseEnterEvent);
        Assert.True(IsMixVisible(fixture));
        Assert.True(fixture.Layout.ActualHeight > height + 60);

        fixture.Raise(fixture.View, Mouse.MouseLeaveEvent);
        Assert.True(IsMixVisible(fixture));
        WaitUntil(() => !fixture.View.Breakdown.IsOpen);
        fixture.Host.Settle();
        Assert.False(IsMixVisible(fixture));
        Assert.Equal(height, fixture.Layout.ActualHeight);
    });

    [Fact]
    public void TheFirstHoverAfterAThemeChangeOpensTheMix() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        foreach (var theme in Enum.GetValues<ThemeKind>())
        {
            fixture.Settings.Theme = theme;
            fixture.Host.ApplyTheme(fixture.Settings);
            Assert.False(IsMixVisible(fixture));
            var row = WeeklyRow(fixture);

            fixture.Raise(row, Mouse.MouseEnterEvent);

            Assert.True(IsMixVisible(fixture), theme.ToString());
            Assert.InRange(row.ActualWidth, 180, 300);
            Assert.InRange(row.ActualHeight, 35, 80);
        }
    });

    [Fact]
    public void GeminiDetailsCoverTheWidgetWithoutChangingItsSize() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(providers: [UsageProvider.Claude, UsageProvider.Gemini]));
        var size = fixture.Layout.RenderSize;
        var status = Assert.Single(fixture.Find<GeminiWidgetStatusButton>());
        Assert.False(fixture.Layout.HasOpenDetails);

        ((IInvokeProvider)new ButtonAutomationPeer(status).GetPattern(PatternInterface.Invoke)!).Invoke();
        fixture.Host.Settle();

        Assert.True(fixture.Layout.HasOpenDetails);
        Assert.Equal(size, fixture.Layout.RenderSize);
        fixture.Settings.GeminiVisible = false;
        fixture.Host.Settle();
        Assert.False(status.IsOpen);
    });

    [Fact]
    public void HoveringOtherRowsDoesNothing() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();

        foreach (var row in fixture.Find<UsageMetricRow>().Where(row => row.Row.Breakdown is null))
        {
            fixture.Raise(row, Mouse.MouseEnterEvent);
        }

        Assert.False(IsMixVisible(fixture));
    });

    [Fact]
    public void ThePointerDoesNotOpenTheMixWhileTheWidgetIsHeld() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        fixture.Interaction.Press(new Point(20, 20), canDrag: true);

        fixture.Raise(WeeklyRow(fixture), Mouse.MouseEnterEvent);
        fixture.Raise((UIElement)fixture.FindById("widget-breakdown")!, Mouse.MouseEnterEvent);
        Assert.False(IsMixVisible(fixture));

        // The pointer is not over the row any more, so letting go opens nothing either.
        fixture.Interaction.Finish();
        fixture.Host.Settle();
        Assert.False(IsMixVisible(fixture));
    });

    [Fact]
    public void ThePinKeepsTheMixOpenAndIsRemembered() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        Assert.Equal(L10n.T("widget_breakdown_pin", AppLanguage.English), Tip(fixture, "widget-breakdown-pin"));

        fixture.Click("widget-breakdown-pin");

        Assert.True(fixture.Settings.WidgetBreakdownPinned);
        Assert.True(IsMixVisible(fixture));
        Assert.Equal(L10n.T("widget_breakdown_unpin", AppLanguage.English), Tip(fixture, "widget-breakdown-pin"));

        fixture.Click("widget-breakdown-title");
        Assert.False(fixture.Settings.WidgetBreakdownPinned);
        Assert.False(IsMixVisible(fixture));
    });

    [Fact]
    public void AnotherLayoutOrThemeClosesTheMix() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        fixture.View.Breakdown.Show();
        fixture.Settings.Theme = ThemeKind.Aura;
        Assert.False(fixture.View.Breakdown.IsOpen);

        fixture.View.Breakdown.Show();
        fixture.Settings.WidgetLayout = WidgetLayoutMode.Horizontal;
        Assert.False(fixture.View.Breakdown.IsOpen);
    });

    [Fact]
    public void WithoutAMixThereIsNoLineForIt() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude());
        fixture.Store.NotifyChanged();
        fixture.Host.Settle();

        Assert.Null(fixture.FindById("widget-breakdown"));
    });

    [Fact]
    public void TheCompanionAppearsAndDisappearsWithItsSetting() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        var height = fixture.Layout.ActualHeight;

        fixture.Settings.CompanionEnabled = false;
        fixture.Host.Settle();

        Assert.Empty(fixture.Find<CompanionPanel>());
        Assert.InRange(height - fixture.Layout.ActualHeight, 81, 85);
    });

    [Fact]
    public void ADisposedLayoutNoLongerListens() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal));
        var replaced = fixture.Layout;
        var rows = WpfTestHost.Descendants<UsageMetricList>(replaced).ToArray();
        var summary = WpfTestHost.Descendants<WidgetSummaryView>(replaced).Single();
        Assert.All(rows, list => Assert.True(list.IsCountingDown));
        Assert.True(summary.IsCountingDown);
        var headroom = summary.HeadroomText;

        fixture.Settings.WidgetLayout = WidgetLayoutMode.Stacked;
        fixture.Host.Settle();
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: 99));
        fixture.Store.NotifyChanged();

        Assert.NotSame(replaced, fixture.Layout);
        Assert.All(rows, list => Assert.False(list.IsCountingDown));
        Assert.False(summary.IsCountingDown);
        Assert.Equal(headroom, summary.HeadroomText);
    });

    [Fact]
    public void AHiddenWidgetStopsCountingAndShowsTheCurrentTimeOnItsReturn() => WpfTestHost.Run(() =>
    {
        var time = new ManualTimeProvider(UsageSamples.Now);
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal), time: time);
        var summary = fixture.Find<WidgetSummaryView>().Single();
        fixture.Host.Hide();
        Assert.False(summary.IsCountingDown);
        Assert.All(fixture.Find<UsageMetricList>(), list => Assert.False(list.IsCountingDown));

        fixture.Host.Show();

        Assert.True(summary.IsCountingDown);
        Assert.All(fixture.Find<UsageMetricList>(), list => Assert.True(list.IsCountingDown));
    });

    [Fact]
    public void TheOverviewShowsTheValuesOfTheReadings() => WpfTestHost.Run(() =>
    {
        var settings = WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal);
        settings.UsageHistoryEnabled = true;
        using var fixture = new WidgetViewFixture(settings);
        var summary = fixture.Find<WidgetSummaryView>().Single();

        Assert.Equal("63%", summary.HeadroomText);
        Assert.Matches("^Claude 1:0[34]:[0-9]{2}$", summary.NextResetText);
        Assert.Equal("3", summary.ResetPassText);
        Assert.Equal(L10n.T("widget_collecting_history", AppLanguage.English), summary.RecentText);

        fixture.Settings.CodexVisible = false;
        fixture.Settings.GeminiVisible = true;
        fixture.Host.Settle();
        Assert.Null(fixture.Find<WidgetSummaryView>().Single().ResetPassText);
    });

    [Fact]
    public void TheMarksOfTheOverviewAreDecorativeDrawings() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal));

        var marks = fixture.Find<WidgetSummaryRow>()
            .Select(row => row.Children.OfType<Path>().Single())
            .ToArray();

        Assert.Equal(4, marks.Length);
        Assert.All(marks, mark =>
        {
            Assert.Equal(new Size(14, 14), mark.RenderSize);
            Assert.False(mark.Focusable);
            Assert.False(mark.IsHitTestVisible);
            Assert.Empty(AutomationProperties.GetName(mark));
        });
    });

    [Fact]
    public void ButtonsShowWhereTheKeyboardIsWithoutTheWindowsLook() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(WidgetLayoutMode.Paged));

        foreach (var id in new[] { "widget-previous", "widget-next", "widget-hide", "widget-breakdown-title", "widget-breakdown-pin" })
        {
            var button = Assert.IsAssignableFrom<Button>(fixture.FindById(id));
            Assert.Null(button.FocusVisualStyle);
            Assert.Contains(
                button.Template.Triggers.OfType<Trigger>(),
                trigger => trigger.Property == UIElement.IsKeyboardFocusedProperty);
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(button)));
        }
    });

    [Fact]
    public void OnlyTheOutlineOfTheCardCutsTheContent() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(theme: ThemeKind.Halo));

        // The glow of a gauge is wider than its row, so nothing between gauge and card may clip it.
        foreach (var row in fixture.Find<UsageMetricRow>())
        {
            for (var parent = VisualTreeHelper.GetParent(row); parent != fixture.Layout; parent = VisualTreeHelper.GetParent(parent))
            {
                Assert.False(((UIElement)parent).ClipToBounds, parent.GetType().Name);
                Assert.Null(((UIElement)parent).Clip);
            }
        }

        Assert.Equal(new Rect(fixture.Layout.RenderSize), fixture.Layout.Clip.Bounds);
    });

    [Fact]
    public void NewContentOfTheSameSizeIsCutAtTheOutlineToo() => WpfTestHost.Run(() =>
    {
        var settings = WidgetViewFixture.CreateSettings(WidgetLayoutMode.Paged, ThemeKind.Aura);
        using var fixture = new WidgetViewFixture(settings);
        var replaced = fixture.Layout;
        var size = replaced.RenderSize;

        settings.GeminiVisible = true;
        fixture.Host.Settle();

        Assert.NotSame(replaced, fixture.Layout);
        Assert.Equal(size, fixture.Layout.RenderSize);
        Assert.NotNull(fixture.Layout.Clip);
        Assert.Equal(new Rect(size), fixture.Layout.Clip.Bounds);
    });

    [Fact]
    public void AWidgetOfOneServiceKeepsItsContentWhenOthersComeOrGo() => WpfTestHost.Run(() =>
    {
        var settings = WidgetViewFixture.CreateSettings(WidgetLayoutMode.Separate, ThemeKind.Aura);
        using var fixture = new WidgetViewFixture(settings, WidgetPanelKind.Claude);
        var layout = fixture.Layout;

        settings.GeminiVisible = true;
        settings.CodexVisible = false;
        fixture.Host.Settle();

        Assert.Same(layout, fixture.Layout);
        Assert.Equal([UsageProvider.Claude], fixture.Sections.Select(section => section.Provider));
    });

    private static UsageMetricRow WeeklyRow(WidgetViewFixture fixture) =>
        fixture.Find<UsageMetricRow>().Single(row => row.Row.Breakdown is not null);

    private static bool IsMixVisible(WidgetViewFixture fixture) =>
        fixture.Find<UsageBreakdownView>().Any(mix => mix.IsVisible);

    private static object? Tip(WidgetViewFixture fixture, string id) => fixture.FindById(id)?.ToolTip;

    private static string? Text(WidgetViewFixture fixture, string id) =>
        fixture.FindById(id) is TextBlock text ? AutomationProperties.GetName(text) : null;

    private static void WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(20);
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                static () => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        }

        Assert.True(condition(), "The widget did not get into the expected state in time.");
    }
}
