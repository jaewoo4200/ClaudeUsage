namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// Decides when a countdown text can change next, ported from the macOS
/// <c>UsageCountdownSchedule</c>: every hour, minute or second depending on the units shown.
/// </summary>
public static class UsageCountdownSchedule
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    /// <summary>Lands just past the whole unit, where the text has already changed.</summary>
    private static readonly TimeSpan PastBoundary = TimeSpan.FromMilliseconds(1);

    /// <returns>Null when the text stays as it is: no reset time, or the reset has passed.</returns>
    public static DateTimeOffset? Next(
        DateTimeOffset now,
        DateTimeOffset? resetsAt,
        bool isWeekly,
        bool shortWeekly)
    {
        if (resetsAt is not { } reset || reset <= now)
        {
            return null;
        }

        var remaining = reset - now;
        var unit = UnitShown(remaining, isWeekly, shortWeekly);
        return now + TimeSpan.FromTicks(remaining.Ticks % unit.Ticks) + PastBoundary;
    }

    private static TimeSpan UnitShown(TimeSpan remaining, bool isWeekly, bool shortWeekly)
    {
        if (!isWeekly || remaining < Hour)
        {
            return Second;
        }

        return shortWeekly && remaining >= Day ? Hour : Minute;
    }
}
