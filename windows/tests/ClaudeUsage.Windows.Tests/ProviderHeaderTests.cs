using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class ProviderHeaderTests
{
    [Theory]
    [InlineData(ProviderStatus.Loading, "Loading…")]
    [InlineData(ProviderStatus.NeedsLogin, null)]
    [InlineData(ProviderStatus.Error, "Load failed")]
    public void ClaudeWithoutAReadingShowsItsStateAndNoPlan(ProviderStatus status, string? expected)
    {
        using var store = Store(ThemeKind.Daangn);
        store.Claude = new ProviderState<ClaudeAccountSnapshot>(status);

        var header = ProviderHeaderState.From(store, UsageProvider.Claude, MetricDensity.Regular);

        Assert.Equal(expected ?? L10n.T("login_required", AppLanguage.English), header.Status);
        Assert.False(header.IsLoaded);
        Assert.Null(header.Plan);
    }

    [Fact]
    public void WidgetsShowAStatusTextOnlyForGemini()
    {
        using var store = Store(ThemeKind.Daangn);

        Assert.Empty(ProviderHeaderState.From(store, UsageProvider.Claude, MetricDensity.Compact).Status);
        Assert.Empty(ProviderHeaderState.From(store, UsageProvider.Codex, MetricDensity.Compact).Status);
        Assert.Equal(
            store.GeminiStatusText,
            ProviderHeaderState.From(store, UsageProvider.Gemini, MetricDensity.Compact).Status);
    }

    [Theory]
    [InlineData(MetricDensity.Regular, 28)]
    [InlineData(MetricDensity.Compact, 18.5)]
    public void GaugeHeaderPutsTheConnectionDotAboveTheName(MetricDensity density, double height) => WpfTestHost.Run(() =>
    {
        using var store = Store(ThemeKind.Halo);
        using var header = new ProviderHeader(store, UsageProvider.Claude, density) { Width = 318 };
        using var host = new WpfTestHost(store.Settings, header);
        host.Show();
        var name = Assert.Single(WpfTestHost.Descendants<GaugeTextElement>(header));
        var dot = Assert.Single(WpfTestHost.Descendants<Ellipse>(header));

        Assert.Equal(height, header.ActualHeight);
        Assert.Equal(Brush(DesignTokens.Resolve(ThemeKind.Halo, dark: false).StatusDot), dot.Fill);
        Assert.True(dot.TranslatePoint(default, name).X >= name.ActualWidth);
        Assert.Equal(
            density == MetricDensity.Regular ? "Claude, Signed in" : "Claude",
            UIElementAutomationPeer.CreatePeerForElement(name).GetName());

        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        Assert.Equal(Brush(DesignTokens.Resolve(ThemeKind.Halo, dark: false).TextTertiary), dot.Fill);
        Assert.Empty(WpfTestHost.Descendants<TrackedText>(header));
    });

    [Theory]
    [InlineData(ThemeKind.Donut)]
    [InlineData(ThemeKind.Daangn)]
    public void StatusAccessorySurvivesThemeChanges(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        using var store = Store(theme);
        var accessory = new Border { Width = 16, Height = 16 };
        using var header = new ProviderHeader(store, UsageProvider.Gemini, MetricDensity.Compact)
        {
            StatusAccessory = accessory,
            Width = 204,
        };
        using var host = new WpfTestHost(store.Settings, header);
        host.Show();

        foreach (var next in new[] { ThemeKind.Aura, ThemeKind.Toss, ThemeKind.Halo, theme })
        {
            store.Settings.Theme = next;
            host.ApplyTheme(store.Settings);
            Assert.Contains(accessory, WpfTestHost.Descendants<Border>(header));
        }

        Assert.Equal(16, accessory.ActualHeight);
        Assert.Empty(WpfTestHost.Descendants<Ellipse>(header));
    });

    [Fact]
    public void CompactTossHeaderIsUppercaseWithoutAnIcon() => WpfTestHost.Run(() =>
    {
        using var store = Store(ThemeKind.Toss);
        using var header = new ProviderHeader(store, UsageProvider.Codex, MetricDensity.Compact) { Width = 204 };
        using var host = new WpfTestHost(store.Settings, header);
        host.Show();

        Assert.Empty(WpfTestHost.Descendants<ProviderIcon>(header));
        Assert.Contains(WpfTestHost.Descendants<TextBlock>(header), text => text.Text == "CODEX");
    });

    [Fact]
    public void CompactBadgeIsDrawnSmallerButKeepsItsFullSpace() => WpfTestHost.Run(() =>
    {
        var settings = new AppSettings { Theme = ThemeKind.Daangn, Appearance = AppearanceMode.Light };
        var badge = new PlanBadge { Plan = "Pro" };
        using var host = new WpfTestHost(settings, badge);
        host.Show();
        var full = badge.RenderSize;

        badge.IsCompact = true;
        host.Settle();

        Assert.Equal(22, full.Height);
        Assert.Equal(full, badge.RenderSize);
        Assert.Equal(0.85, badge.RenderTransform.Value.M11);

        badge.Plan = null;
        Assert.Equal(Visibility.Collapsed, badge.Visibility);
    });

    [Theory]
    [InlineData(72, "72%")]
    [InlineData(12.5, "12.5%")]
    [InlineData(0.04, "0%")]
    public void ServiceSharesShowAtMostOneDecimal(double percent, string expected) =>
        Assert.Equal(expected, UsageBreakdownView.PercentText(percent, AppLanguage.English));

    [Fact]
    public void WeeklyMixPanelListsEveryServiceAndFollowsTheLanguage() => WpfTestHost.Run(() =>
    {
        var settings = new AppSettings { Theme = ThemeKind.Donut, Appearance = AppearanceMode.Light };
        var view = new UsageBreakdownView(isCompact: false) { Width = 300 };
        using var host = new WpfTestHost(settings, view);
        host.Show();
        Assert.Null(view.Child);
        var mix = new ClaudeUsageBreakdown(
            UsageSamples.Now,
            null,
            [new ClaudeUsageBreakdownRow("claude_code", "Claude Code", 80.5), new ClaudeUsageBreakdownRow("other", "Other", 19.5)]);

        view.Show(mix, AppLanguage.English);
        host.Settle();
        Assert.Equal(["Weekly breakdown", "Weekly usage by service", "Claude Code", "80.5%", "Other", "19.5%"], Texts(view)[..6]);
        Assert.StartsWith("As of ", Texts(view)[^1], StringComparison.Ordinal);

        view.Show(mix, AppLanguage.Korean);
        host.Settle();
        Assert.Contains("주간 사용 내역", Texts(view));
        Assert.Contains("기타", Texts(view));
    });

    // The percentage is docked before the name, so sort by position as a reader would.
    private static string[] Texts(UsageBreakdownView view) =>
        [.. WpfTestHost.Descendants<TextBlock>(view)
            .Select(text => (Text: text.PlainText(), At: text.TranslatePoint(default, view)))
            .OrderBy(text => Math.Round(text.At.Y))
            .ThenBy(text => text.At.X)
            .Select(text => text.Text)];

    private static System.Windows.Media.Brush Brush(System.Windows.Media.Color color) => color.ToBrush();

    private static UsageStore Store(ThemeKind theme)
    {
        var settings = new AppSettings
        {
            Theme = theme,
            Appearance = AppearanceMode.Light,
            Language = AppLanguage.English,
        };
        return new UsageStore(settings, new ManualTimeProvider(UsageSamples.Now))
        {
            Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude()),
            Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex()),
            Gemini = ProviderState<GeminiUsageData>.Loaded(UsageSamples.Gemini()),
        };
    }
}
