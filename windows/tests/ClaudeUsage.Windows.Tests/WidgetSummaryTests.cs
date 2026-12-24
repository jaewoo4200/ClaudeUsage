using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Widgets;

namespace ClaudeUsage.Windows.Tests;

public sealed class WidgetSummaryTests
{
    [Theory]
    [InlineData(0, "100%", UsageLevel.Ok)]
    [InlineData(69.9, "30%", UsageLevel.Ok)]
    [InlineData(70, "30%", UsageLevel.Warning)]
    [InlineData(89.9, "10%", UsageLevel.Warning)]
    [InlineData(90, "10%", UsageLevel.Danger)]
    [InlineData(120, "0%", UsageLevel.Danger)]
    public void HeadroomIsWhatTheMostUsedLimitLeaves(double used, string headroom, UsageLevel level)
    {
        using var store = Create();
        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: used, sevenDay: 0));
        store.Settings.CodexVisible = false;

        var summary = WidgetSummary.From(store, UsageTrend.Empty);

        // The model limit of the sample is at 24 %.
        Assert.Equal(used < 24 ? "76%" : headroom, summary.Headroom);
        Assert.Equal(level, summary.Level);
    }

    [Fact]
    public void WithoutReadingsTheValuesAreDashes()
    {
        using var store = new UsageStore(EnglishSettings(), new ManualTimeProvider(UsageSamples.Now));

        var summary = WidgetSummary.From(store, UsageTrend.Empty);

        Assert.Equal("–", summary.Headroom);
        Assert.Null(summary.NextReset);
        Assert.Null(summary.ResetPasses);
    }

    [Fact]
    public void TheNextResetIsTheEarliestOneOfTheVisibleServices()
    {
        using var store = Create();
        store.Gemini = ProviderState<GeminiUsageData>.Loaded(UsageSamples.Gemini());

        Assert.Equal(
            new WidgetNextReset("Claude", UsageSamples.Now.AddHours(1), IsWeekly: false),
            WidgetSummary.From(store, UsageTrend.Empty).NextReset);

        store.Settings.ClaudeVisible = false;
        Assert.Equal("Codex", WidgetSummary.From(store, UsageTrend.Empty).NextReset?.ProviderName);

        store.Settings.GeminiVisible = true;
        Assert.Equal("Gemini", WidgetSummary.From(store, UsageTrend.Empty).NextReset?.ProviderName);
    }

    [Fact]
    public void ResetPassesAreShownOnlyWhileCodexIsVisible()
    {
        using var store = Create();

        Assert.Equal("3", WidgetSummary.From(store, UsageTrend.Empty).ResetPasses);

        store.Settings.CodexVisible = false;
        Assert.Null(WidgetSummary.From(store, UsageTrend.Empty).ResetPasses);
    }

    [Fact]
    public void TheEarliestExpiryStandsBesideTheNumberOfPasses()
    {
        using var store = Create();
        store.Settings.Language = AppLanguage.Korean;
        var expiry = UsageSamples.Now.AddDays(5);
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(WithPasses(new OpenAIRateLimitResetCredits(
            2,
            [
                Pass("a", expiry.AddDays(3)),
                Pass("b", expiry),
            ])));

        var day = expiry.ToLocalTime();
        Assert.Equal($"2장 · {day.Month}/{day.Day}", WidgetSummary.From(store, UsageTrend.Empty).ResetPasses);
    }

    [Fact]
    public void NoUsablePassIsSaidInWords()
    {
        using var store = Create();
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(WithPasses(new OpenAIRateLimitResetCredits(0, [])));

        Assert.Equal(
            L10n.T("widget_reset_credits_none", AppLanguage.English),
            WidgetSummary.From(store, UsageTrend.Empty).ResetPasses);
    }

    [Fact]
    public void TheLastHourPrefersResetThenTokensThenPercent()
    {
        using var store = Create();
        var trend = UsageTrend.Empty with { Points = [20, 21], PercentPerHour = 2.04 };

        Assert.Equal("+2.0%p", Recent(trend));
        Assert.Equal("+12.4K tok", Recent(trend with { RecentTokenDelta = 12_400 }));
        Assert.Equal(
            L10n.T("widget_reset_detected", AppLanguage.English),
            Recent(trend with { RecentTokenDelta = 12_400, ResetDetected = true }));
        Assert.Equal(
            L10n.T("widget_no_recent_change", AppLanguage.English),
            Recent(trend with { PercentPerHour = 0.05 }));
        Assert.Equal(L10n.T("widget_collecting_history", AppLanguage.English), Recent(UsageTrend.Empty));

        store.Settings.UsageHistoryEnabled = false;
        Assert.Equal(L10n.T("widget_history_off", AppLanguage.English), Recent(trend));

        string Recent(UsageTrend current) => WidgetSummary.From(store, current).RecentActivity;
    }

    [Fact]
    public void SectionTextsAreThoseOfMacOS()
    {
        using var store = new UsageStore(EnglishSettings(), new ManualTimeProvider(UsageSamples.Now));

        store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        Assert.Equal("Please sign in from the tray", State(UsageProvider.Claude).Text);
        store.Claude = new ProviderState<ClaudeAccountSnapshot>(ProviderStatus.Error);
        Assert.Equal(L10n.T("load_failed", AppLanguage.English), State(UsageProvider.Claude).Text);
        Assert.Equal("WarningBrush", State(UsageProvider.Claude).TextBrush);
        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        Assert.Equal(WidgetSectionContent.Loading, State(UsageProvider.Claude).Content);

        store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
        Assert.Equal(L10n.T("openai_not_connected", AppLanguage.English), State(UsageProvider.Codex).Text);
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(new OpenAIUsageData("pro", null, null, []));
        Assert.Equal(L10n.T("usage_unavailable", AppLanguage.English), State(UsageProvider.Codex).Text);

        Assert.Equal(WidgetSectionContent.Status, State(UsageProvider.Gemini).Content);
        Assert.Equal(store.GeminiStatusText, State(UsageProvider.Gemini).Text);

        WidgetSectionState State(UsageProvider provider) => WidgetSectionState.From(store, provider);
    }

    private static UsageStore Create()
    {
        var store = new UsageStore(EnglishSettings(), new ManualTimeProvider(UsageSamples.Now));
        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude());
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());
        return store;
    }

    private static AppSettings EnglishSettings() => new()
    {
        Language = AppLanguage.English,
        ClaudeVisible = true,
        CodexVisible = true,
        GeminiVisible = false,
        UsageHistoryEnabled = true,
    };

    private static OpenAIRateLimitResetCredit Pass(string id, DateTimeOffset expiresAt) =>
        new(id, null, "available", null, expiresAt, null, null);

    private static OpenAIUsageData WithPasses(OpenAIRateLimitResetCredits passes) => new(
        "pro",
        UsageSamples.Codex().RateLimit,
        null,
        [],
        rateLimitResetCredits: passes);
}
