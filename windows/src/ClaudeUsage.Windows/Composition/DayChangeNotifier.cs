using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Composition;

/// <summary>
/// Tells the app when the local day changed, so yesterday's tokens and costs disappear at midnight
/// and not with the next refresh.
/// </summary>
internal sealed class DayChangeNotifier : IDisposable
{
    private readonly Action _dayChanged;
    private readonly TimeProvider _time;
    private readonly ICountdownSubscription _subscription;
    private DateOnly? _day;

    public DayChangeNotifier(CountdownClock clock, Action dayChanged, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _dayChanged = dayChanged ?? throw new ArgumentNullException(nameof(dayChanged));
        _time = time ?? TimeProvider.System;
        _subscription = clock.Subscribe(OnDue);
    }

    public void Dispose() => _subscription.Dispose();

    private DateTimeOffset? OnDue(DateTimeOffset now)
    {
        // The user can change the zone while the app runs.
        var zone = _time.LocalTimeZone;
        var today = LocalDay.Of(now, zone);
        if (_day is { } day && day != today)
        {
            _dayChanged();
        }

        _day = today;
        return StartOf(today.AddDays(1), zone);
    }

    /// <summary>The first moment of a day. Some zones skip midnight when daylight time starts.</summary>
    private static DateTimeOffset StartOf(DateOnly day, TimeZoneInfo zone)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        while (zone.IsInvalidTime(start))
        {
            start = start.AddMinutes(15);
        }

        return new DateTimeOffset(start, zone.GetUtcOffset(start));
    }
}
