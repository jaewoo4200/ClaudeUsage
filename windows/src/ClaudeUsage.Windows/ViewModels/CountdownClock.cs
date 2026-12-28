using System.Windows.Threading;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// One timer for every visible countdown. It sleeps until the earliest text can change and stops
/// while nobody subscribes, so hidden windows cost nothing.
/// </summary>
/// <remarks>Subscribe, refresh and dispose on the UI thread only.</remarks>
public sealed class CountdownClock : IDisposable
{
    // Timers do not count time spent asleep and wall clocks can be adjusted, so no wait is long.
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ShortestWait = TimeSpan.FromMilliseconds(1);

    [ThreadStatic]
    private static CountdownClock? _shared;

    private readonly TimeProvider _time;
    private readonly Dispatcher? _dispatcher;
    private readonly bool _watchesSystemClock;
    private readonly List<Subscription> _subscriptions = [];
    private ITimer? _timer;
    private bool _isDisposed;

    /// <param name="dispatcher">Where updates run. Null runs them on the timer's own thread.</param>
    public CountdownClock(TimeProvider time, Dispatcher? dispatcher = null, bool watchesSystemClock = false)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _dispatcher = dispatcher;
        _watchesSystemClock = watchesSystemClock;
    }

    /// <summary>The clock of the calling UI thread. All windows of the app share it.</summary>
    public static CountdownClock Shared => _shared ??= new CountdownClock(
        TimeProvider.System,
        Dispatcher.CurrentDispatcher,
        watchesSystemClock: true);

    public DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>When the timer fires next, or null while it is stopped.</summary>
    internal DateTimeOffset? NextTick { get; private set; }

    /// <summary>
    /// Calls <paramref name="update"/> now and again at every time it returns. Null means that its
    /// text no longer changes.
    /// </summary>
    public ICountdownSubscription Subscribe(Func<DateTimeOffset, DateTimeOffset?> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_subscriptions.Count == 0)
        {
            StartWatchingSystemClock();
        }

        var subscription = new Subscription(this, update);
        _subscriptions.Add(subscription);
        subscription.Refresh();
        return subscription;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _subscriptions.Clear();
        Stop();
    }

    /// <summary>Updates every text after the time, the time zone or the power state changed.</summary>
    internal void FollowSystemClock()
    {
        TimeZoneInfo.ClearCachedData();
        RefreshAll();
    }

    private void Remove(Subscription subscription)
    {
        if (!_subscriptions.Remove(subscription))
        {
            return;
        }

        if (_subscriptions.Count == 0)
        {
            Stop();
        }
        else
        {
            Arm();
        }
    }

    private void Stop()
    {
        StopWatchingSystemClock();
        NextTick = null;
        _timer?.Dispose();
        _timer = null;
    }

    private void Arm()
    {
        NextTick = _subscriptions.Min(subscription => subscription.DueAt);
        if (NextTick is not { } next)
        {
            _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var wait = next - Now;
        wait = wait < ShortestWait ? ShortestWait : wait > LongestWait ? LongestWait : wait;
        if (_timer is null)
        {
            _timer = _time.CreateTimer(_ => RunOnDispatcher(OnTimer), null, wait, Timeout.InfiniteTimeSpan);
        }
        else
        {
            _timer.Change(wait, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTimer()
    {
        if (_subscriptions.Count == 0)
        {
            return;
        }

        var now = Now;
        foreach (var subscription in _subscriptions.ToArray())
        {
            if (subscription.DueAt <= now)
            {
                subscription.Update(now);
            }
        }

        if (_subscriptions.Count > 0)
        {
            Arm();
        }
    }

    private void RefreshAll()
    {
        var now = Now;
        foreach (var subscription in _subscriptions.ToArray())
        {
            subscription.Update(now);
        }

        if (_subscriptions.Count > 0)
        {
            Arm();
        }
    }

    private void RunOnDispatcher(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            action();
        }
        else if (!_dispatcher.HasShutdownStarted)
        {
            _ = _dispatcher.BeginInvoke(DispatcherPriority.Render, action);
        }
    }

    private void StartWatchingSystemClock()
    {
        if (_watchesSystemClock)
        {
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.TimeChanged += OnTimeChanged;
        }
    }

    private void StopWatchingSystemClock()
    {
        if (_watchesSystemClock)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.TimeChanged -= OnTimeChanged;
        }
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            RunOnDispatcher(FollowSystemClock);
        }
    }

    private void OnTimeChanged(object? sender, EventArgs e) => RunOnDispatcher(FollowSystemClock);

    private sealed class Subscription(CountdownClock clock, Func<DateTimeOffset, DateTimeOffset?> update)
        : ICountdownSubscription
    {
        public DateTimeOffset? DueAt { get; private set; }

        public void Update(DateTimeOffset now) => DueAt = update(now);

        public void Refresh()
        {
            Update(clock.Now);
            if (clock._subscriptions.Contains(this))
            {
                clock.Arm();
            }
        }

        public void Dispose() => clock.Remove(this);
    }
}

public interface ICountdownSubscription : IDisposable
{
    /// <summary>Updates at once, for example after the reset time changed.</summary>
    void Refresh();
}
