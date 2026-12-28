using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>What the shared store makes of Codex readings: Spark filter, titles, history and reset passes.</summary>
public sealed class CodexUsagePresentationTests : IDisposable
{
    private readonly ManualTimeProvider _time = new(UsageSamples.Now);
    private readonly AppSettings _settings = new() { Language = AppLanguage.English };
    private readonly UsageStore _store;

    public CodexUsagePresentationTests() => _store = new UsageStore(_settings, _time);

    public void Dispose() => _store.Dispose();

    [Fact]
    public void SparkLimitsCanBeHiddenWithoutChangingTheReading()
    {
        var usage = StressUsage();
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(usage);
        var changes = 0;
        _store.Changed += (_, _) => changes++;
        var hidden = _store.MetricsFor(UsageProvider.Codex);
        var pressureWithout = _store.HistorySnapshot().Pressure;

        _settings.ShowCodexSpark = true;

        var all = _store.MetricsFor(UsageProvider.Codex);
        Assert.Equal(1, changes);
        Assert.Same(usage, _store.Codex.Usage);
        Assert.Equal(hidden.Count + 2, all.Count);
        Assert.Equal(2, all.Count(IsSparkTitle));
        Assert.DoesNotContain(hidden, IsSparkTitle);
        Assert.Equal(31, pressureWithout);
        Assert.Equal(87, _store.HistorySnapshot().Pressure);

        static bool IsSparkTitle(UsageDisplayMetric metric) =>
            metric.Title.Contains("codex-spark", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AnUnrelatedModelWithSparkInItsNameStaysVisible()
    {
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(Usage([Model("Sparkle-1", "sparkle_1", 5)]));

        Assert.Contains(
            _store.MetricsFor(UsageProvider.Codex),
            metric => metric.Title == "Sparkle-1 · 5-hour");
    }

    [Fact]
    public void StandardRowsShowOnlyTheirWindowAndResetFromTheRemainingTime()
    {
        _store.CodexUpdatedAt = UsageSamples.Now;
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(new OpenAIUsageData(
            "pro",
            new OpenAIRateLimit(new OpenAIUsageWindow(20, null, 900, 18_000), Window(31, 604_800)),
            null,
            []));

        var rows = _store.MetricsFor(UsageProvider.Codex);

        Assert.Equal(["5-hour", "7-day"], rows.Select(row => row.Title));
        Assert.Equal(UsageSamples.Now.AddSeconds(900), rows[0].ResetsAt);
    }

    [Fact]
    public void HistoryKeepsCodeReviewAndNamesTheWindowInEnglish()
    {
        _settings.Language = AppLanguage.Korean;
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(new OpenAIUsageData(
            "pro",
            new OpenAIRateLimit(Window(20, 18_000), null),
            new OpenAIRateLimit(Window(64, 604_800), null),
            [Model("GPT-5.6-Sol", "gpt_5_6_sol", 24)]));

        var snapshot = _store.HistorySnapshot();

        Assert.Equal(
            ["Code Review · weekly", "GPT-5.6-Sol · 5-hour"],
            snapshot.OpenAIModelCounters.Select(counter => counter.Label).Order(StringComparer.Ordinal));
        Assert.Equal(64, snapshot.OpenAIModelMaximum);
        Assert.Equal(64, snapshot.Pressure);
    }

    [Fact]
    public void ResetPassesAreKnownOnlyWhenCodexSentThem()
    {
        const string limits = """ "rateLimits":{"primary":{"usedPercent":1}} """;

        Assert.Null(CodexUsageMapper.Parse("{" + limits + "}").RateLimitResetCredits);
        Assert.Equal(
            0,
            CodexUsageMapper.Parse("{" + limits + """, "rateLimitResetCredits":{"availableCount":0}}""")
                .RateLimitResetCredits?.UsableCount(UsageSamples.Now));
    }

    private static OpenAIUsageData StressUsage() => Usage(
    [
        Model("GPT-5.6-Sol", "gpt_5_6_sol", 24, 11),
        Model("GPT-5.6-Terra", "gpt_5_6_terra", 24, 11),
        Model("GPT-5.6-Luna", "gpt_5_6_luna", 24, 11),
        Model("GPT-5.3-Codex-Spark", "gpt_5_3_codex_spark", 87, 11),
    ]);

    private static OpenAIUsageData Usage(IEnumerable<OpenAIAdditionalRateLimit> models) => new(
        "pro",
        new OpenAIRateLimit(Window(20, 18_000), Window(31, 604_800)),
        null,
        models);

    private static OpenAIAdditionalRateLimit Model(
        string name,
        string feature,
        double fiveHour,
        double? weekly = null) => new(
        name,
        feature,
        new OpenAIRateLimit(Window(fiveHour, 18_000), weekly is { } used ? Window(used, 604_800) : null));

    private static OpenAIUsageWindow Window(double used, int seconds) => new(used, null, null, seconds);
}
