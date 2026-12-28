using System.Globalization;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Diagnostics;

/// <summary>Invented readings for the screenshot and smoke modes.</summary>
public static class VisualTestData
{
    public static void Fill(UsageStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var now = store.Now;
        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(Claude(now));
        store.ClaudeUpdatedAt = now;
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(Codex(now));
        store.CodexUpdatedAt = now;
        store.Gemini = ProviderState<GeminiUsageData>.Loaded(new GeminiUsageData(
            new GeminiUsageWindow(24, now.AddHours(3).AddMinutes(12)),
            new GeminiUsageWindow(41, now.AddDays(4).AddHours(6)),
            "TIER1"));
        store.GeminiUpdatedAt = now;
        store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(
            1_284_000,
            now,
            new TokenCostEstimate(now, 7.42, PricedRecords: 64));
        store.CodexLocalCost = new TokenCostEstimate(now, 3.18, PricedRecords: 21, UnpricedRecords: 1);
    }

    /// <summary>Two days of samples ending now, oldest first.</summary>
    public static IEnumerable<(DateTimeOffset At, UsageHistorySnapshot Snapshot)> History(DateTimeOffset now)
    {
        const int hours = 48;
        for (var hour = hours; hour >= 0; hour--)
        {
            var step = hours - hour;
            yield return (now.AddHours(-hour), new UsageHistorySnapshot(
                claudeFiveHour: 8 + step % 5 * 9,
                claudeWeekly: 4 + step * 0.3,
                openAIFiveHour: 5 + step % 6 * 6,
                openAIWeekly: 2 + step * 0.2,
                claudeTodayTokens: 20_000L * (step + 1),
                openAITodayTokens: 9_000L * (step + 1),
                claudeModelCounters: [new("seven_day_fable", "Claude Fable", 6 + step * 0.4)],
                geminiFiveHour: 3 + step % 5 * 5,
                geminiWeekly: 10 + step * 0.6));
        }
    }

    private static ClaudeAccountSnapshot Claude(DateTimeOffset now)
    {
        var weeklyReset = now.AddDays(3).AddHours(11).AddMinutes(19);
        return new ClaudeAccountSnapshot(
            new ClaudeOrganization("visual-test", "Visual QA", ["claude_max"], "max_20x"),
            new ClaudeUsageData(
                fiveHour: new ClaudeUsageWindow(37, now.AddHours(1).AddMinutes(4)),
                sevenDay: new ClaudeUsageWindow(18, weeklyReset),
                sevenDayFable: new ClaudeUsageWindow(24, weeklyReset),
                sevenDayBreakdown: new ClaudeUsageBreakdown(
                    now.AddMinutes(-12),
                    now.AddDays(-3),
                    [
                        new ClaudeUsageBreakdownRow("claude_code", "Claude Code", 61),
                        new ClaudeUsageBreakdownRow("chat", "Chat", 27),
                        new ClaudeUsageBreakdownRow("cowork", "Cowork", 12),
                    ])));
    }

    private static OpenAIUsageData Codex(DateTimeOffset now) => new(
        planType: "pro",
        rateLimit: new OpenAIRateLimit(
            new OpenAIUsageWindow(12, now.AddHours(4).AddMinutes(41), null, 5 * 60 * 60),
            new OpenAIUsageWindow(3, now.AddDays(6).AddHours(22).AddMinutes(39), null, 7 * 24 * 60 * 60)),
        codeReviewRateLimit: null,
        additionalRateLimits: [],
        tokenActivity: new OpenAITokenActivity(
            new OpenAITokenUsageSummary(24_800_000, 1_420_000, 7_200, 4, 12),
            [new OpenAITokenDailyBucket(now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 212_400)]),
        rateLimitResetCredits: new OpenAIRateLimitResetCredits(3, []));
}
