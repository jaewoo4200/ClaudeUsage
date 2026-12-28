using System.Globalization;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// The remaining time on a usage row, ported from the macOS <c>GaugeCountdown</c>. A weekly limit
/// reads "3d 11h 19m", then "11h 19m", and in its last hour "0:45:12" like the 5-hour limit. Only
/// leading zero units are dropped, and a limit that is past its reset stays at "0:00:00".
/// </summary>
public static class GaugeCountdown
{
    public const string UnavailableText = "–";

    private const long SecondsPerDay = 86_400;
    private const long SecondsPerHour = 3_600;
    private const long SecondsPerMinute = 60;

    /// <param name="shortWeekly">Drops the minutes while a weekly limit has a day or more left.</param>
    public static string Text(DateTimeOffset? resetsAt, DateTimeOffset now, bool isWeekly, bool shortWeekly) =>
        resetsAt is { } reset ? Format(reset - now, isWeekly, shortWeekly) : UnavailableText;

    public static string Format(TimeSpan remaining, bool isWeekly, bool shortWeekly)
    {
        var total = Math.Max(0, (long)remaining.TotalSeconds);
        var days = total / SecondsPerDay;
        var hours = total % SecondsPerDay / SecondsPerHour;
        var minutes = total % SecondsPerHour / SecondsPerMinute;
        var culture = CultureInfo.InvariantCulture;
        if (isWeekly && days > 0)
        {
            return shortWeekly
                ? string.Create(culture, $"{days}d {hours}h")
                : string.Create(culture, $"{days}d {hours}h {minutes}m");
        }

        if (isWeekly && hours > 0)
        {
            return string.Create(culture, $"{hours}h {minutes}m");
        }

        return string.Create(
            culture,
            $"{total / SecondsPerHour}:{minutes:00}:{total % SecondsPerMinute:00}");
    }
}
