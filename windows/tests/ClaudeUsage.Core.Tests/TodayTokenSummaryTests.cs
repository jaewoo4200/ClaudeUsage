using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class TodayTokenSummaryTests
{
    private static readonly TodayTokenState Pending = TodayTokenState.Pending;
    private static readonly TodayTokenState Disabled = TodayTokenState.Disabled;
    private static readonly TodayTokenState Unavailable = TodayTokenState.Unavailable;
    private static readonly TodayTokenState Hidden = TodayTokenState.Hidden;

    private static readonly TimeZoneInfo Seoul =
        TimeZoneInfo.CreateCustomTimeZone("Test/Seoul", TimeSpan.FromHours(9), "Seoul", "Seoul");

    [Fact]
    public void TheTotalNeedsEveryShownProviderAndKeepsARealZero()
    {
        Assert.Equal(0, Summary(Count(0), Count(0)).Total);
        Assert.Equal(2_888_319, Summary(Count(12_400), Count(2_875_919)).Total);
        Assert.Null(Summary(Count(0), Pending).Total);
        Assert.Null(Summary(Disabled, Count(0)).Total);
        Assert.Null(Summary(Pending, Unavailable).ReportedTotal);
        Assert.Equal(123, Summary(Count(123), Pending).ReportedTotal);
    }

    [Fact]
    public void AHiddenProviderIsLeftOutOfTheTotals()
    {
        Assert.Equal(1_000, Summary(Count(1_000), Hidden).Total);
        Assert.Equal(2_500, Summary(Hidden, Count(2_500)).Total);
        Assert.Equal(0, Summary(Hidden, Count(0)).Total);
        Assert.Null(Summary(Pending, Hidden).Total);
        Assert.Equal(7, Summary(Hidden, Count(7)).ReportedTotal);
        Assert.Null(Summary(Hidden, Hidden).Total);
        Assert.Null(Summary(Hidden, Hidden).ReportedTotal);
    }

    [Fact]
    public void NegativeCountsAreUnknownAndHugeOnesDoNotOverflow()
    {
        Assert.Null(Summary(Count(-1), Count(5)).Total);
        Assert.Equal(5, Summary(Count(-1), Count(5)).ReportedTotal);
        Assert.Equal(long.MaxValue, Summary(Count(long.MaxValue), Count(5)).Total);
    }

    [Fact]
    public void ServerBucketsFollowTheRequestedDayAndNeverFallBackToYesterday()
    {
        var shortlyAfterMidnight = new DateTimeOffset(2026, 9, 16, 15, 5, 0, TimeSpan.Zero);
        var inSeoul = LocalDay.Of(shortlyAfterMidnight, Seoul);
        var activity = Activity(("2026-09-16", 21_205_852), ("2026-09-17", 0));
        Assert.Equal(0, activity.TokensOn(inSeoul));
        Assert.Equal(21_205_852, activity.TokensOn(LocalDay.Of(shortlyAfterMidnight, TimeZoneInfo.Utc)));

        var delayed = Activity(("2026-09-16", 21_205_852));

        Assert.Null(delayed.TokensOn(inSeoul));
        Assert.Equal(21_205_852, delayed.LatestBucketBefore(inSeoul)?.Tokens);
    }

    [Fact]
    public void TheLatestReportSkipsInvalidAndFutureBuckets()
    {
        var today = new DateOnly(2026, 9, 17);
        var activity = Activity(
            ("2026-09-16", 123),
            ("2026-09-15", 456),
            ("2026-09-17", -1),
            ("2026-09-18", 999),
            ("2026-02-30", 999));

        Assert.Null(activity.TokensOn(today));
        Assert.Equal("2026-09-16", activity.LatestBucketBefore(today)?.StartDate);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1_000, "1.0K")]
    [InlineData(1_150, "1.1K")]
    [InlineData(1_250, "1.2K")]
    [InlineData(1_350, "1.4K")]
    [InlineData(1_750, "1.8K")]
    [InlineData(2_250, "2.2K")]
    [InlineData(12_400, "12.4K")]
    [InlineData(999_949, "999.9K")]
    [InlineData(999_999, "1000.0K")]
    [InlineData(1_000_000, "1.0M")]
    [InlineData(1_250_000, "1.2M")]
    [InlineData(1_250_001, "1.3M")]
    [InlineData(2_875_919, "2.9M")]
    [InlineData(1_000_000_000, "1.0B")]
    [InlineData(7_250_000_000, "7.2B")]
    [InlineData(-5, "-5")]
    public void CompactCountsRoundLikeTheMacApp(long tokens, string expected) =>
        Assert.Equal(expected, TokenCountFormatter.Compact(tokens));

    [Fact]
    public void CompactCountsUseAPointInEveryCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal("2.9M", TokenCountFormatter.Compact(2_875_919));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    private static TodayTokenState Count(long tokens) => TodayTokenState.Available(tokens);

    private static TodayTokenSummary Summary(TodayTokenState claude, TodayTokenState codex) =>
        new(claude, codex, LatestCodexBucket: null);

    private static OpenAITokenActivity Activity(params (string Date, long Tokens)[] buckets) =>
        new(summary: null, buckets.Select(bucket => new OpenAITokenDailyBucket(bucket.Date, bucket.Tokens)));
}
