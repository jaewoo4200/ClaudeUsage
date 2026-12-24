using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.History;

/// <summary>One sample as the trend sees it: hidden services are already removed.</summary>
internal sealed record UsageTrendReading(DateTimeOffset At, UsageHistorySnapshot Snapshot);

internal static class UsageTrendCalculator
{
    /// <summary>A change over less than this says nothing about the hourly pace.</summary>
    private static readonly TimeSpan MinimumPaceDuration = TimeSpan.FromMinutes(1);

    private static readonly Func<UsageHistorySnapshot, long?>[] DailyTotals =
    [
        snapshot => snapshot.ClaudeTodayTokens,
        snapshot => snapshot.OpenAITodayTokens,
    ];

    /// <param name="readings">Oldest first, inside the trend window.</param>
    /// <param name="now">The end of the trend window.</param>
    /// <param name="options">Reset and point limits.</param>
    /// <param name="timeZone">Decides which readings belong to the same day.</param>
    public static UsageTrend Calculate(
        IReadOnlyList<UsageTrendReading> readings,
        DateTimeOffset now,
        UsageHistoryOptions options,
        TimeZoneInfo timeZone)
    {
        if (readings.Count == 0)
        {
            return UsageTrend.Empty;
        }

        var latestReset = LatestResetIndex(readings, options.ResetDropThreshold);
        var segment = readings.Skip(latestReset ?? 0).ToArray();
        var pressures = segment
            .Where(reading => reading.Snapshot.Pressure is not null)
            .Select(reading => (reading.At, Value: reading.Snapshot.Pressure!.Value))
            .ToArray();
        var (delta, perHour) = Pace(pressures);

        return new UsageTrend(
            pressures.TakeLast(options.MaximumTrendPoints).Select(pressure => pressure.Value).ToArray(),
            delta,
            perHour,
            TokenDelta(segment, timeZone),
            latestReset is { } index && now - readings[index].At <= options.RefreshedDuration);
    }

    private static int? LatestResetIndex(IReadOnlyList<UsageTrendReading> readings, double threshold)
    {
        for (var index = readings.Count - 1; index > 0; index--)
        {
            if (UsageHistoryStore.IsReset(
                    readings[index - 1].Snapshot,
                    readings[index].Snapshot,
                    threshold))
            {
                return index;
            }
        }

        return null;
    }

    private static (double? Delta, double? PerHour) Pace((DateTimeOffset At, double Value)[] pressures)
    {
        if (pressures.Length == 0)
        {
            return (null, null);
        }

        var duration = pressures[^1].At - pressures[0].At;
        if (duration < MinimumPaceDuration)
        {
            return (null, null);
        }

        var delta = Math.Max(0, pressures[^1].Value - pressures[0].Value);
        return (delta, Math.Min(100, delta / duration.TotalHours));
    }

    /// <summary>
    /// Growth of today's totals, or null when it cannot be known. A total that appears, disappears
    /// or shrinks inside the window says nothing about the last hour, and totals restart at midnight.
    /// </summary>
    private static long? TokenDelta(IReadOnlyList<UsageTrendReading> segment, TimeZoneInfo timeZone)
    {
        if (LocalDay.Of(segment[0].At, timeZone) != LocalDay.Of(segment[^1].At, timeZone))
        {
            return null;
        }

        long? growth = null;
        foreach (var dailyTotal in DailyTotals)
        {
            var totals = segment.Select(reading => dailyTotal(reading.Snapshot)).OfType<long>().ToArray();
            if (totals.Length == 0)
            {
                continue;
            }

            if (totals.Length != segment.Count || !NeverShrinksOrGoesNegative(totals))
            {
                return null;
            }

            growth = SaturatingAdd(growth ?? 0, totals[^1] - totals[0]);
        }

        return growth;
    }

    private static bool NeverShrinksOrGoesNegative(long[] totals) =>
        totals[0] >= 0 && totals.Zip(totals.Skip(1)).All(pair => pair.First <= pair.Second);

    private static long SaturatingAdd(long left, long right) =>
        left > long.MaxValue - right ? long.MaxValue : left + right;
}
