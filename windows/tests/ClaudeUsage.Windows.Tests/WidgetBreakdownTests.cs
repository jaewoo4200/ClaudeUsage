using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The Claude weekly mix follows the readings wherever a widget layout puts it.</summary>
public sealed class WidgetBreakdownTests
{
    private const string Panel = "widget-breakdown";

    public static TheoryData<WidgetLayoutMode> Layouts() => new(Enum.GetValues<WidgetLayoutMode>());

    [Theory]
    [MemberData(nameof(Layouts))]
    public void TheMixAppearsWithTheFirstReading(WidgetLayoutMode layout) => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture(layout, hasReadings: false);
        Assert.Null(fixture.FindById(Panel));

        Show(fixture, codePercent: 61);

        Assert.NotNull(fixture.FindById(Panel));
        Assert.Contains("61%", Texts(fixture));
    });

    [Theory]
    [MemberData(nameof(Layouts))]
    public void TheMixShowsTheNewestValues(WidgetLayoutMode layout) => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture(layout);
        Show(fixture, codePercent: 61);

        Show(fixture, codePercent: 48);

        Assert.Contains("48%", Texts(fixture));
        Assert.DoesNotContain("61%", Texts(fixture));
    });

    [Theory]
    [MemberData(nameof(Layouts))]
    public void TheMixLeavesWithTheAccount(WidgetLayoutMode layout) => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture(layout);
        Show(fixture, codePercent: 61);

        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        fixture.Host.Settle();

        Assert.Null(fixture.FindById(Panel));
    });

    [Theory]
    [MemberData(nameof(Layouts))]
    public void TheMixFollowsTheLanguage(WidgetLayoutMode layout) => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture(layout);
        Show(fixture, codePercent: 61);
        Assert.Contains(L10n.T("breakdown_share", AppLanguage.English), Texts(fixture));

        fixture.Settings.Language = AppLanguage.Korean;
        fixture.Host.Settle();

        Assert.Contains(L10n.T("breakdown_share", AppLanguage.Korean), Texts(fixture));
        Assert.DoesNotContain(L10n.T("breakdown_share", AppLanguage.English), Texts(fixture));
    });

    [Fact]
    public void AClosedWidgetNoLongerListens() => WpfTestHost.Run(() =>
    {
        var fixture = Fixture(WidgetLayoutMode.Horizontal);
        Show(fixture, codePercent: 61);
        var mix = Assert.Single(fixture.Find<UsageBreakdownView>());

        fixture.View.Dispose();
        Show(fixture, codePercent: 48);

        Assert.DoesNotContain("48%", WpfTestHost.Descendants<TextBlock>(mix).Select(text => text.Text));
        fixture.Dispose();
    });

    private static WidgetViewFixture Fixture(WidgetLayoutMode layout, bool hasReadings = true)
    {
        var settings = WidgetViewFixture.CreateSettings(layout);
        settings.WidgetBreakdownPinned = true;
        var kind = layout == WidgetLayoutMode.Separate ? WidgetPanelKind.Claude : WidgetPanelKind.Combined;
        return new WidgetViewFixture(settings, kind, hasReadings: hasReadings);
    }

    private static void Show(WidgetViewFixture fixture, double codePercent)
    {
        var breakdown = new ClaudeUsageBreakdown(
            UsageSamples.Now,
            UsageSamples.Now.AddDays(-3),
            [
                new ClaudeUsageBreakdownRow("claude_code", "Claude Code", codePercent),
                new ClaudeUsageBreakdownRow("chat", "Chat", 99 - codePercent),
            ]);
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(
            UsageSamples.Claude(breakdown: breakdown));
        fixture.Host.Settle();
    }

    private static List<string> Texts(WidgetViewFixture fixture) =>
        [.. fixture.Find<UsageBreakdownView>()
            .SelectMany(WpfTestHost.Descendants<TextBlock>)
            .Where(text => text.IsVisible)
            .Select(text => AutomationProperties.GetName(text) is { Length: > 0 } name ? name : text.Text)];
}
