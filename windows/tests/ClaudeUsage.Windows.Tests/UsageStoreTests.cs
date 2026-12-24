using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageStoreTests : IDisposable
{
    private readonly ManualTimeProvider _time = new(UsageSamples.Now);
    private readonly AppSettings _settings = new() { Language = AppLanguage.English };
    private readonly UsageStore _store;

    public UsageStoreTests() => _store = new UsageStore(_settings, _time);

    public void Dispose() => _store.Dispose();

    [Fact]
    public void ClaudeRowsFollowTheMacOrderAndFableBorrowsTheWeeklyReset()
    {
        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude());

        var rows = _store.MetricsFor(UsageProvider.Claude);

        Assert.Equal(["five_hour", "seven_day", "seven_day_fable"], rows.Select(row => row.Id));
        Assert.Equal([false, true, true], rows.Select(row => row.IsWeekly));
        Assert.Equal(UsageSamples.Now.AddDays(3), rows[2].ResetsAt);
    }

    [Theory]
    [InlineData("seven_day_new_model", "New Model")]
    [InlineData("seven_day_cowork_usage", "Cowork")]
    [InlineData("seven_day_fable_preview", "Claude Fable")]
    [InlineData("seven_day_", "7-day")]
    public void UnknownWeeklyLimitsGetAReadableTitle(string id, string expected) =>
        Assert.Equal(expected, UsageDisplayMetrics.DynamicClaudeTitle(id, AppLanguage.English));

    [Fact]
    public void SparkLimitsAppearOnlyWhenAskedFor()
    {
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());
        Assert.DoesNotContain(
            _store.MetricsFor(UsageProvider.Codex),
            row => row.Title.Contains("Spark", StringComparison.Ordinal));

        _settings.ShowCodexSpark = true;

        Assert.Contains(
            _store.MetricsFor(UsageProvider.Codex),
            row => row.Title.StartsWith("GPT-5-Codex-Spark · ", StringComparison.Ordinal));
    }

    [Fact]
    public void ZeroUtilizationIsAReadingAndUltraFallsBackToTheWeeklyWindow()
    {
        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: 0));
        Assert.Equal("0%", _store.MenuValue(UsageProvider.Claude));

        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: null));
        Assert.Equal("18%", _store.MenuValue(UsageProvider.Claude));
    }

    [Theory]
    [InlineData(ProviderStatus.Loading, "…")]
    [InlineData(ProviderStatus.Reconnecting, "…")]
    [InlineData(ProviderStatus.Error, "!")]
    [InlineData(ProviderStatus.Stale, "!")]
    [InlineData(ProviderStatus.NeedsLogin, "—")]
    public void MenuValueWithoutAReadingDescribesTheState(ProviderStatus status, string expected)
    {
        _store.Gemini = new ProviderState<GeminiUsageData>(status);

        Assert.Equal(expected, _store.MenuValue(UsageProvider.Gemini));
    }

    [Fact]
    public void StaleGeminiKeepsItsReadingButIsNotRecordedInHistory()
    {
        _settings.GeminiVisible = true;
        _store.Gemini = new ProviderState<GeminiUsageData>(
            ProviderStatus.Stale,
            UsageSamples.Gemini(),
            new LocalizedMessage("gemini_network_error"));

        Assert.Equal("11%", _store.MenuValue(UsageProvider.Gemini));
        Assert.Null(_store.HistorySnapshot().GeminiFiveHour);

        _store.Gemini = ProviderState<GeminiUsageData>.Loaded(UsageSamples.Gemini());
        Assert.Equal(11, _store.HistorySnapshot().GeminiFiveHour);
    }

    [Fact]
    public void HiddenProvidersLeaveTheHistorySnapshotAndTheHighestReading()
    {
        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: 80));
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());
        Assert.Equal(80, _store.HighestPrimaryUtilization);

        Assert.True(_settings.SetProviderVisible(UsageProvider.Claude, false));

        Assert.Equal(20, _store.HighestPrimaryUtilization);
        Assert.Null(_store.HistorySnapshot().ClaudeFiveHour);
        Assert.Equal(20, _store.HistorySnapshot().OpenAIFiveHour);
        Assert.False(_settings.SetProviderVisible(UsageProvider.Codex, false));
    }

    [Fact]
    public void ALoneWeeklyCodexWindowIsRecordedAsWeekly()
    {
        var weeklyOnly = new OpenAIUsageData(
            "plus",
            new OpenAIRateLimit(new OpenAIUsageWindow(64, null, null, 7 * 24 * 60 * 60), null),
            null,
            []);
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(weeklyOnly);

        var snapshot = _store.HistorySnapshot();

        Assert.Null(snapshot.OpenAIFiveHour);
        Assert.Equal(64, snapshot.OpenAIWeekly);
    }

    [Fact]
    public void TokenTotalNeedsEveryShownProvider()
    {
        _settings.UsageHistoryEnabled = true;
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());
        Assert.Equal(TodayTokenStatus.Pending, _store.TodayTokens().Claude.Status);
        Assert.Null(_store.TodayTokens().Total);
        Assert.Equal(12_400, _store.TodayTokens().ReportedTotal);

        _store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(600, UsageSamples.Now);
        Assert.Equal(13_000, _store.TodayTokens().Total);

        _settings.ClaudeVisible = false;
        Assert.Equal(12_400, _store.TodayTokens().Total);
    }

    [Fact]
    public void YesterdaysTokensAreNotTodaysAfterMidnight()
    {
        _settings.UsageHistoryEnabled = true;
        _store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(600, UsageSamples.Now);
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());

        _time.Advance(TimeSpan.FromHours(15));

        Assert.Null(_store.ClaudeTokensToday);
        Assert.Equal(TodayTokenStatus.Pending, _store.TodayTokens().Codex.Status);
        Assert.Equal("2026-11-24", _store.TodayTokens().LatestCodexBucket?.StartDate);
    }

    [Fact]
    public void AnEmptyBreakdownIsTreatedAsNone()
    {
        var empty = new ClaudeUsageBreakdown(UsageSamples.Now, null, []);
        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(breakdown: empty));

        Assert.Null(_store.ClaudeWeeklyBreakdown);
    }

    [Fact]
    public void MessagesFollowALaterLanguageChange()
    {
        _store.Codex = ProviderState<OpenAIUsageData>.Failed(
            new LocalizedMessage("network_error_prefix", "HTTP 503"));
        var english = _store.ErrorTextOf(UsageProvider.Codex);
        var changes = 0;
        _store.Changed += (_, _) => changes++;

        _settings.Language = AppLanguage.Korean;

        var korean = _store.ErrorTextOf(UsageProvider.Codex);
        Assert.NotEqual(english, korean);
        Assert.EndsWith("HTTP 503", korean, StringComparison.Ordinal);
        Assert.Equal(1, changes);
    }
}
