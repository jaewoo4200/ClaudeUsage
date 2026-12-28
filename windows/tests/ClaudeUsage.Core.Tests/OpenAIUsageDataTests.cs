using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class OpenAIUsageDataTests
{
    [Fact]
    public void Counters_UsesDurationToResolveWindowKindAndSuppressesDuplicateIds()
    {
        var usage = new OpenAIUsageData(
            "business_plus",
            new OpenAIRateLimit(
                new OpenAIUsageWindow(20, null, null, 604_800),
                new OpenAIUsageWindow(30, null, null, 604_800)),
            null,
            []);

        var counter = Assert.Single(usage.Counters);
        Assert.Equal(OpenAIWindowKind.Weekly, counter.Kind);
        Assert.Equal("openai-standard-weekly", counter.Id);
        Assert.Equal("Business Plus", usage.PlanDisplayName);
    }

    [Fact]
    public void ResetCredits_UsesAvailableCountOnlyWhenDetailedCreditsAreAbsent()
    {
        var credits = new OpenAIRateLimitResetCredits(3, []);

        Assert.Equal(3, credits.UsableCount(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void TokenActivity_LooksUpExactCalendarBucket()
    {
        var activity = new OpenAITokenActivity(
            summary: null,
            [
                new OpenAITokenDailyBucket("2026-07-09", 10),
                new OpenAITokenDailyBucket("2026-07-10", 20),
            ]);

        Assert.Equal(20, activity.TokensOn(new DateOnly(2026, 7, 10)));
        Assert.Null(activity.TokensOn(new DateOnly(2026, 7, 11)));
    }

    [Fact]
    public void TokenActivity_UsesTheAskedCalendarDayAndNeverYesterday()
    {
        var shortlyAfterMidnight = new DateTimeOffset(2026, 9, 16, 15, 5, 0, TimeSpan.Zero);
        var inSeoul = DateOnly.FromDateTime(shortlyAfterMidnight.ToOffset(TimeSpan.FromHours(9)).DateTime);
        var inUtc = DateOnly.FromDateTime(shortlyAfterMidnight.DateTime);
        var activity = Activity(("2026-09-16", 21_205_852), ("2026-09-17", 0));
        var delayed = Activity(("2026-09-16", 21_205_852));

        Assert.Equal(0, activity.TokensOn(inSeoul));
        Assert.Equal(21_205_852, activity.TokensOn(inUtc));
        Assert.Null(delayed.TokensOn(inSeoul));
        Assert.Equal(21_205_852, delayed.LatestBucketBefore(inSeoul)?.Tokens);
    }

    [Fact]
    public void TokenActivity_IgnoresNegativeImpossibleAndFutureBuckets()
    {
        var activity = Activity(
            ("2026-09-16", 123),
            ("2026-09-15", 456),
            ("2026-09-17", -1),
            ("2026-09-18", 999),
            ("2026-02-30", 999),
            ("2026-9-16", 999));
        var today = new DateOnly(2026, 9, 17);

        Assert.Null(activity.TokensOn(today));
        Assert.Equal("2026-09-16", activity.LatestBucketBefore(today)?.StartDate);
        Assert.Null(activity.LatestBucketBefore(new DateOnly(2026, 9, 15)));
    }

    [Fact]
    public void Counters_ListStandardWindowsFirstAndNameModelLimitsAsSent()
    {
        var usage = new OpenAIUsageData(
            "pro",
            Limit(16, 30),
            null,
            [new OpenAIAdditionalRateLimit("GPT-5.3-Codex-Spark", "codex_bengalfox", Limit(2, 4))]);

        Assert.Equal("Pro", usage.PlanDisplayName);
        Assert.Equal(
            [
                "openai-standard-five-hour",
                "openai-standard-weekly",
                "openai-model-codex-bengalfox-five-hour",
                "openai-model-codex-bengalfox-weekly",
            ],
            usage.Counters.Select(counter => counter.Id));
        Assert.Equal([16, 30, 2, 4], usage.Counters.Select(counter => counter.Window.UsedPercent));
        Assert.Equal("GPT-5.3-Codex-Spark", usage.Counters[2].Name);
    }

    [Fact]
    public void Counters_KeepBothHalvesOfASplitModelLimit()
    {
        var usage = new OpenAIUsageData(
            null,
            Limit(22, null),
            null,
            [
                new OpenAIAdditionalRateLimit("GPT-5.6-Luna", "gpt_5_6_luna", Limit(9, null)),
                new OpenAIAdditionalRateLimit(
                    "GPT-5.6-Luna Weekly",
                    "gpt_5_6_luna",
                    new OpenAIRateLimit(new OpenAIUsageWindow(31, null, null, 604_800), null)),
            ]);

        Assert.Equal(
            [9, 31],
            usage.Counters
                .Where(counter => counter.Scope == OpenAIUsageCounterScope.Model)
                .Select(counter => counter.Window.UsedPercent));
        Assert.Equal(usage.Counters.Count, usage.Counters.Select(counter => counter.Id).Distinct().Count());
    }

    [Fact]
    public void Counters_SortModelNamesWithoutCaseByTheCurrentCulture()
    {
        var usage = new OpenAIUsageData(
            null,
            Limit(1, null),
            null,
            [
                new OpenAIAdditionalRateLimit("zeta", "z", Limit(1, null)),
                new OpenAIAdditionalRateLimit("Émile", "e", Limit(1, null)),
                new OpenAIAdditionalRateLimit("alpha", "a", Limit(1, null)),
                new OpenAIAdditionalRateLimit("Beta", "b", Limit(1, null)),
            ]);

        Assert.Equal(
            ["alpha", "Beta", "Émile", "zeta"],
            usage.Counters.Select(counter => counter.Name).OfType<string>());
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData("", "—")]
    [InlineData("GO", "Go")]
    [InlineData("education", "Edu")]
    [InlineData("self_serve_business", "Self Serve Business")]
    public void PlanDisplayName_FollowsTheMacWording(string? plan, string expected) =>
        Assert.Equal(expected, new OpenAIUsageData(plan, Limit(1, null), null, []).PlanDisplayName);

    [Fact]
    public void ResetTime_FallsBackToTheRemainingSeconds()
    {
        var now = new DateTimeOffset(2026, 9, 17, 5, 0, 0, TimeSpan.Zero);

        Assert.Equal(now.AddHours(1), new OpenAIUsageWindow(1, now.AddHours(1), 60, null).GetResetTime(now));
        Assert.Equal(now.AddSeconds(900), new OpenAIUsageWindow(1, null, 900, null).GetResetTime(now));
        Assert.Null(new OpenAIUsageWindow(1, null, 0, null).GetResetTime(now));
    }

    private static OpenAITokenActivity Activity(params (string Day, long Tokens)[] buckets) =>
        new(null, buckets.Select(bucket => new OpenAITokenDailyBucket(bucket.Day, bucket.Tokens)));

    private static OpenAIRateLimit Limit(double primary, double? secondary) => new(
        new OpenAIUsageWindow(primary, null, null, 18_000),
        secondary is { } percent ? new OpenAIUsageWindow(percent, null, null, 604_800) : null);
}
