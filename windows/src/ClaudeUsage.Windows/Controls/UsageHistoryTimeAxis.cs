using System.Globalization;
using System.Text.RegularExpressions;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Places and names the ticks of the time axis like Swift Charts does on macOS: about five, a round
/// step apart, counted from the first sample's own minute, hour or day. A 70-minute span that
/// starts at 16:16 is marked at 16:31, 16:46, 17:01 and 17:16.
/// </summary>
internal static partial class UsageHistoryTimeAxis
{
    private const double DesiredTickCount = 5;

    private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);
    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);

    private static readonly TimeSpan[] Steps =
    [
        .. new[] { 1, 2, 5, 10, 15, 30 }.Select(minutes => TimeSpan.FromMinutes(minutes)),
        .. new[] { 1, 2, 3, 4, 6, 12 }.Select(hours => TimeSpan.FromHours(hours)),
        .. new[] { 1, 2, 3, 7 }.Select(days => TimeSpan.FromDays(days)),
    ];

    /// <summary>Ticks between two instants, in the local time of the given zone.</summary>
    public static IReadOnlyList<DateTimeOffset> Ticks(
        DateTimeOffset start,
        DateTimeOffset end,
        TimeZoneInfo? timeZone = null)
    {
        var zone = timeZone ?? TimeZoneInfo.Local;
        var step = StepFor(end - start);
        var origin = Origin(TimeZoneInfo.ConvertTime(start, zone), step);
        var ticks = new List<DateTimeOffset>();
        var previous = DateTimeOffset.MinValue;
        for (var index = 0; ; index++)
        {
            var tick = step < OneHour
                ? origin + (step * index)
                : ToInstant(origin.DateTime + (step * index), zone);
            if (tick > end)
            {
                return ticks;
            }

            if (tick >= start && tick > previous)
            {
                ticks.Add(tick);
            }

            previous = tick;
        }
    }

    /// <summary>
    /// The clock time for ranges up to a day, otherwise month and day. The selected range decides,
    /// not how much of it has samples. Both follow the Windows region, not the app language.
    /// </summary>
    public static string FormatLabel(
        DateTime local,
        UsageHistoryRange range,
        CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        if (range is UsageHistoryRange.Hour or UsageHistoryRange.Day)
        {
            return local.ToString(culture.DateTimeFormat.ShortTimePattern, culture);
        }

        // The region's own data, because a customised short date may not follow its field order.
        var region = CultureInfo.GetCultureInfo(culture.Name);
        return local.ToString(MonthDayPattern(region), region);
    }

    private static TimeSpan StepFor(TimeSpan span) => Steps
        .Reverse()
        .MinBy(step => Math.Abs((span / step) - DesiredTickCount));

    private static DateTimeOffset Origin(DateTimeOffset local, TimeSpan step)
    {
        var unit = step < OneHour ? TimeSpan.FromMinutes(1) : step < OneDay ? OneHour : OneDay;
        return local.AddTicks(-(local.DateTime.Ticks % unit.Ticks));
    }

    /// <summary>Hours and days follow the wall clock, so a clock change does not shift later labels.</summary>
    private static DateTimeOffset ToInstant(DateTime local, TimeZoneInfo zone)
    {
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    /// <summary>The short date without its year, with a two-digit month and a plain day.</summary>
    private static string MonthDayPattern(CultureInfo culture)
    {
        var withoutYear = YearWithSeparator().Replace(culture.DateTimeFormat.ShortDatePattern, string.Empty);
        return DayField().Replace(MonthField().Replace(withoutYear, "MM"), "d");
    }

    [GeneratedRegex(@"^[^Md]*y+[^Md]*|[^Md]*y+.*$")]
    private static partial Regex YearWithSeparator();

    [GeneratedRegex("M+")]
    private static partial Regex MonthField();

    [GeneratedRegex("d+")]
    private static partial Regex DayField();
}
