using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class GaugeCountdownTests
{
    private static readonly DateTimeOffset Now = UsageSamples.Now;

    [Theory]
    [InlineData("3.11:19:05", true, true, "3d 11h")]
    [InlineData("3.11:19:05", true, false, "3d 11h 19m")]
    [InlineData("3.00:05:00", true, true, "3d 0h")]
    [InlineData("1.00:00:00", true, false, "1d 0h 0m")]
    [InlineData("11:19:05", true, true, "11h 19m")]
    [InlineData("11:19:05", true, false, "11h 19m")]
    [InlineData("23:59:59", true, true, "23h 59m")]
    [InlineData("00:45:12", true, true, "0:45:12")]
    [InlineData("00:45:12", true, false, "0:45:12")]
    [InlineData("02:29:59", false, true, "2:29:59")]
    [InlineData("02:29:59", false, false, "2:29:59")]
    [InlineData("00:05:03", false, true, "0:05:03")]
    [InlineData("00:00:00", true, true, "0:00:00")]
    [InlineData("-00:00:30", false, true, "0:00:00")]
    public void RemainingTimeUsesTheUnitsOfTheMacGauges(
        string remaining,
        bool isWeekly,
        bool shortWeekly,
        string expected) => Assert.Equal(
            expected,
            GaugeCountdown.Format(TimeSpan.Parse(remaining, null), isWeekly, shortWeekly));

    [Fact]
    public void SessionLimitLongerThanADayKeepsCountingInHours() =>
        Assert.Equal("26:00:00", GaugeCountdown.Format(TimeSpan.FromHours(26), isWeekly: false, shortWeekly: true));

    [Fact]
    public void PassedResetStaysAtZeroAndAMissingOneShowsADash()
    {
        Assert.Equal("0:00:00", GaugeCountdown.Text(Now.AddSeconds(-5), Now, isWeekly: true, shortWeekly: true));
        Assert.Equal("–", GaugeCountdown.Text(null, Now, isWeekly: true, shortWeekly: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public void ScheduleStopsWithoutAFutureReset(int? secondsUntilReset)
    {
        DateTimeOffset? reset = secondsUntilReset is { } seconds ? Now.AddSeconds(seconds) : null;

        Assert.Null(UsageCountdownSchedule.Next(Now, reset, isWeekly: true, shortWeekly: false));
    }

    [Fact]
    public void WeeklyScheduleTicksEveryMinuteAndEverySecondInItsLastHour()
    {
        var reset = Now.AddSeconds(3665.5);

        var ticks = Ticks(reset, isWeekly: true, shortWeekly: false, count: 4);

        Assert.Equal([5.501, 60, 1], Steps(ticks));
        Assert.Equal("0:59:59", GaugeCountdown.Text(reset, ticks[2], isWeekly: true, shortWeekly: false));
    }

    [Fact]
    public void SessionScheduleTicksEverySecondAndEndsAtTheReset()
    {
        var ticks = Ticks(Now.AddSeconds(2.5), isWeekly: false, shortWeekly: false, count: 10);

        Assert.Equal(4, ticks.Count);
        Assert.Equal(1, (ticks[2] - ticks[1]).TotalSeconds, precision: 3);
        Assert.Equal(2.501, (ticks[3] - Now).TotalSeconds, precision: 3);
    }

    [Fact]
    public void ShortWeeklyScheduleWaitsForWholeHoursWhileDaysAreShown()
    {
        var reset = Now.AddSeconds(86_465.5);

        var ticks = Ticks(reset, isWeekly: true, shortWeekly: true, count: 3);

        Assert.Equal([65.501, 60], Steps(ticks));
        Assert.Equal("23h 59m", GaugeCountdown.Text(reset, ticks[1], isWeekly: true, shortWeekly: true));
    }

    private static List<DateTimeOffset> Ticks(DateTimeOffset reset, bool isWeekly, bool shortWeekly, int count)
    {
        var ticks = new List<DateTimeOffset> { Now };
        while (ticks.Count < count
            && UsageCountdownSchedule.Next(ticks[^1], reset, isWeekly, shortWeekly) is { } next)
        {
            ticks.Add(next);
        }

        return ticks;
    }

    private static double[] Steps(IReadOnlyList<DateTimeOffset> ticks) =>
        [.. ticks.Zip(ticks.Skip(1), (from, to) => Math.Round((to - from).TotalSeconds, 3))];
}
