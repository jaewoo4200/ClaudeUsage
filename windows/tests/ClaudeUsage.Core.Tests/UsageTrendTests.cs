using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class UsageTrendTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 9, 17, 5, 0, 0, TimeSpan.Zero);

    private readonly TemporaryHistoryFile _file = new();

    public void Dispose() => _file.Dispose();

    [Fact]
    public void HiddenProviderDoesNotAffectTheTrend()
    {
        var store = _file.CreateStore();
        store.Record(Sample(10, 20, 100, 100), Now.AddHours(-1), force: true);
        store.Record(Sample(12, 80, 100, 900_000), Now, force: true);

        var trend = store.Trend(Now, calendarTimeZone: TimeZoneInfo.Utc, showCodex: false);

        Assert.Equal([10d, 12d], trend.Points);
        Assert.Equal(2, trend.PercentPerHour);
        Assert.Equal(0, trend.RecentTokenDelta);
        Assert.False(trend.ResetDetected);
    }

    [Fact]
    public void ResetOfAHiddenProviderIsNotReported()
    {
        var store = _file.CreateStore();
        store.Record(Sample(10, 90, null, null), Now.AddMinutes(-10), force: true);
        store.Record(Sample(12, 5, null, null), Now, force: true);

        Assert.True(store.Trend(Now).ResetDetected);
        Assert.False(store.Trend(Now, showCodex: false).ResetDetected);
    }

    [Fact]
    public void GeminiDrivesTheTrendOnlyWhileItIsShown()
    {
        var store = _file.CreateStore();
        store.Record(new UsageHistorySnapshot(claudeWeekly: 5, geminiWeekly: 40), Now.AddHours(-1), force: true);
        store.Record(new UsageHistorySnapshot(claudeWeekly: 6, geminiWeekly: 50), Now, force: true);

        Assert.Equal([40d, 50d], store.Trend(Now).Points);
        Assert.Equal([5d, 6d], store.Trend(Now, showGemini: false).Points);
        Assert.Empty(store.Trend(Now, showClaude: false, showGemini: false).Points);
    }

    // A total that arrives late, disappears or shrinks says nothing about the last hour.
    [Theory]
    [InlineData(null, "0,-", "0,2875919")]
    [InlineData(null, "0,2875919", "0,-")]
    [InlineData(null, "0,100", "0,-", "0,200")]
    [InlineData(null, "100,100", "50,200")]
    [InlineData(null, "-,-", "-,-")]
    [InlineData(null, "-5,0", "10,0")]
    [InlineData(150L, "100,200", "150,300")]
    [InlineData(50L, "100,-", "150,-")]
    [InlineData(0L, "100,200")]
    public void TokenGrowthUsesOnlyConsistentlyReportedTotals(long? expected, params string[] totals)
    {
        var store = _file.CreateStore();
        for (var index = 0; index < totals.Length; index++)
        {
            store.Record(
                WithTotals(totals[index]),
                Now.AddMinutes((index - totals.Length + 1) * 5),
                force: true);
        }

        var trend = store.Trend(Now, calendarTimeZone: TimeZoneInfo.Utc);

        Assert.Equal(expected, trend.RecentTokenDelta);
    }

    [Fact]
    public void TokenGrowthDoesNotBridgeLocalMidnight()
    {
        var seoul = TimeZoneInfo.CreateCustomTimeZone("Test/Seoul", TimeSpan.FromHours(9), "Seoul", "Seoul");
        var localMidnight = new DateTimeOffset(2026, 9, 17, 0, 0, 0, seoul.BaseUtcOffset);
        var store = _file.CreateStore();
        store.Record(WithTotals("0,0"), localMidnight.AddSeconds(30).AddMinutes(-5), force: true);
        store.Record(WithTotals("100,100"), localMidnight.AddSeconds(30), force: true);

        var end = localMidnight.AddSeconds(30);

        Assert.Null(store.Trend(end, calendarTimeZone: seoul).RecentTokenDelta);
        Assert.Equal(200, store.Trend(end, calendarTimeZone: TimeZoneInfo.Utc).RecentTokenDelta);
    }

    [Fact]
    public void TokenGrowthCountsFromTheLatestReset()
    {
        var store = _file.CreateStore();
        store.Record(Sample(90, null, 100, 0), Now.AddMinutes(-20), force: true);
        store.Record(Sample(5, null, 400, 0), Now.AddMinutes(-10), force: true);
        store.Record(Sample(6, null, 450, 0), Now, force: true);

        Assert.Equal(50, store.Trend(Now, calendarTimeZone: TimeZoneInfo.Utc).RecentTokenDelta);
    }

    [Fact]
    public void PaceNeedsAtLeastOneMinuteAndNeverDropsBelowZero()
    {
        var store = _file.CreateStore();
        store.Record(Sample(20, null, null, null), Now.AddSeconds(-30), force: true);
        store.Record(Sample(30, null, null, null), Now, force: true);
        Assert.Null(store.Trend(Now).PercentPerHour);

        store.Record(Sample(25, null, null, null), Now.AddMinutes(10), force: true);
        store.Record(Sample(18, null, null, null), Now.AddMinutes(20), force: true);
        var falling = store.Trend(Now.AddMinutes(20));
        Assert.Equal(0, falling.DeltaPercent);
        Assert.Equal(0, falling.PercentPerHour);
    }

    [Fact]
    public void TrendKeepsTheLastTwentyFourPoints()
    {
        var store = _file.CreateStore();
        for (var minute = 0; minute < 30; minute++)
        {
            store.Record(Sample(minute, null, null, null), Now.AddMinutes(minute - 29), force: true);
        }

        var points = store.Trend(Now).Points;

        Assert.Equal(24, points.Count);
        Assert.Equal(6, points[0]);
        Assert.Equal(29, points[^1]);
    }

    private static UsageHistorySnapshot WithTotals(string totals)
    {
        var parts = totals.Split(',');
        return Sample(20, 30, Total(parts[0]), Total(parts[1]));
    }

    private static long? Total(string text) =>
        text == "-" ? null : long.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static UsageHistorySnapshot Sample(double? claude, double? codex, long? claudeTokens, long? codexTokens) =>
        new(
            claudeFiveHour: claude,
            openAIFiveHour: codex,
            claudeTodayTokens: claudeTokens,
            openAITodayTokens: codexTokens);
}
