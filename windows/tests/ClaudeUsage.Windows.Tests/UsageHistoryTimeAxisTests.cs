using System.Globalization;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageHistoryTimeAxisTests
{
    private static readonly TimeZoneInfo Seoul = TimeZoneInfo.CreateCustomTimeZone(
        "Test/Seoul", TimeSpan.FromHours(9), "Seoul", "Seoul");

    // Both cases are read off macOS screenshots.
    [Fact]
    public void SeventyMinutesAreMarkedEveryQuarterFromTheFirstMinute()
    {
        var start = At(24, 16, 16, 26);

        var ticks = UsageHistoryTimeAxis.Ticks(start, start.AddMinutes(70), Seoul);

        Assert.Equal(["16:31", "16:46", "17:01", "17:16"], Times(ticks));
    }

    [Fact]
    public void FifteenHoursAreMarkedEveryThreeFromTheFirstHour()
    {
        var start = At(24, 2, 46, 10);

        var ticks = UsageHistoryTimeAxis.Ticks(start, start.AddHours(14).AddMinutes(50), Seoul);

        Assert.Equal(["05:00", "08:00", "11:00", "14:00", "17:00"], Times(ticks));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(60, 4)]
    [InlineData(24 * 60, 4)]
    [InlineData(7 * 24 * 60, 3)]
    [InlineData(14 * 24 * 60, 4)]
    public void EveryRangeHasAReadableNumberOfTicks(int minutes, int expected)
    {
        var start = At(1, 10, 0, 30);

        var ticks = UsageHistoryTimeAxis.Ticks(start, start.AddMinutes(minutes), Seoul);

        Assert.All(ticks, tick => Assert.InRange(tick, start, start.AddMinutes(minutes)));
        Assert.Equal(expected, ticks.Count);
    }

    [Fact]
    public void DaysAreMarkedAtLocalMidnightAcrossAClockChange()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        var start = new DateTimeOffset(2026, 10, 22, 14, 0, 0, TimeSpan.FromHours(2));

        var ticks = UsageHistoryTimeAxis.Ticks(start, start.AddDays(5), berlin);

        Assert.Equal(["23 00:00", "24 00:00", "25 00:00", "26 00:00", "27 00:00"],
            ticks.Select(tick => tick.ToString("dd HH:mm", CultureInfo.InvariantCulture)));
        Assert.Equal(TimeSpan.FromHours(1), ticks[^1].Offset);
    }

    [Fact]
    public void AnHourThatDoesNotExistIsMarkedAfterTheClockChange()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        var start = new DateTimeOffset(2026, 3, 29, 0, 10, 0, TimeSpan.FromHours(1));

        var ticks = UsageHistoryTimeAxis.Ticks(start, start.AddHours(5), berlin);

        Assert.Equal(ticks.Distinct(), ticks);
        Assert.Equal(["01:00", "03:00", "04:00", "05:00", "06:00"], Times(ticks));
    }

    [Theory]
    [InlineData("en-US", UsageHistoryRange.Hour, "3:07 PM")]
    [InlineData("en-US", UsageHistoryRange.Day, "3:07 PM")]
    [InlineData("en-US", UsageHistoryRange.Week, "12/4")]
    [InlineData("en-US", UsageHistoryRange.TwoWeeks, "12/4")]
    [InlineData("ko-KR", UsageHistoryRange.Day, "오후 3:07")]
    [InlineData("ko-KR", UsageHistoryRange.Week, "12. 4.")]
    [InlineData("en-GB", UsageHistoryRange.Week, "4/12")]
    [InlineData("ja-JP", UsageHistoryRange.Week, "12/4")]
    [InlineData("de-DE", UsageHistoryRange.Week, "4.12")]
    public void LabelsFollowTheSelectedRangeAndTheRegion(string culture, UsageHistoryRange range, string expected)
    {
        var label = UsageHistoryTimeAxis.FormatLabel(
            new DateTime(2026, 12, 4, 15, 7, 0),
            range,
            CultureInfo.GetCultureInfo(culture));

        Assert.Equal(expected, label.Replace('\u202F', ' ').Replace('\u00A0', ' '));
    }

    [Fact]
    public void ClockLabelsUseTheUsersOwnTimeFormat()
    {
        var culture = new CultureInfo("en-US") { DateTimeFormat = { ShortTimePattern = "HH:mm" } };

        Assert.Equal(
            "15:07",
            UsageHistoryTimeAxis.FormatLabel(new DateTime(2026, 12, 4, 15, 7, 0), UsageHistoryRange.Day, culture));
    }

    private static DateTimeOffset At(int day, int hour, int minute, int second) =>
        new(2026, 11, day, hour, minute, second, Seoul.BaseUtcOffset);

    private static IEnumerable<string> Times(IEnumerable<DateTimeOffset> ticks) =>
        ticks.Select(tick => tick.ToString("HH:mm", CultureInfo.InvariantCulture));
}
