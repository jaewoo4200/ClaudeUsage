using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Made-up readings shared by the store, refresher and surface tests.</summary>
internal static class UsageSamples
{
    public static readonly DateTimeOffset Now = new(2026, 11, 24, 10, 0, 0, TimeSpan.FromHours(9));

    public static ClaudeAccountSnapshot Claude(
        double? fiveHour = 37,
        double? sevenDay = 18,
        ClaudeUsageBreakdown? breakdown = null) => new(
        new ClaudeOrganization("org", "Example", ["claude_max"], "max_5x"),
        new ClaudeUsageData(
            fiveHour: fiveHour is { } five ? new ClaudeUsageWindow(five, Now.AddHours(1)) : null,
            sevenDay: sevenDay is { } week ? new ClaudeUsageWindow(week, Now.AddDays(3)) : null,
            sevenDayFable: new ClaudeUsageWindow(24, null),
            sevenDayBreakdown: breakdown));

    public static OpenAIUsageData Codex(long? todayTokens = 12_400) => new(
        planType: "pro",
        rateLimit: new OpenAIRateLimit(
            new OpenAIUsageWindow(20, Now.AddHours(5), null, 5 * 60 * 60),
            new OpenAIUsageWindow(45, Now.AddDays(6), null, 7 * 24 * 60 * 60)),
        codeReviewRateLimit: null,
        additionalRateLimits:
        [
            new OpenAIAdditionalRateLimit(
                "GPT-5-Codex-Spark",
                "codex_spark",
                new OpenAIRateLimit(new OpenAIUsageWindow(90, null, null, 5 * 60 * 60), null)),
        ],
        tokenActivity: new OpenAITokenActivity(
            new OpenAITokenUsageSummary(248_000, 42_000, 7_200, 4, 12),
            todayTokens is { } tokens
                ? [new OpenAITokenDailyBucket("2026-11-23", 900), new OpenAITokenDailyBucket("2026-11-24", tokens)]
                : [new OpenAITokenDailyBucket("2026-11-23", 900)]),
        rateLimitResetCredits: new OpenAIRateLimitResetCredits(3, []));

    public static GeminiUsageData Gemini(double fiveHour = 11) => new(
        new GeminiUsageWindow(fiveHour, Now.AddHours(2)),
        new GeminiUsageWindow(33, Now.AddDays(2)),
        "TIER1");
}
