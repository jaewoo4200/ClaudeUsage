using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class CountdownClockTests : IDisposable
{
    private readonly ManualTimeProvider _time = new(UsageSamples.Now);
    private readonly CountdownClock _clock;

    public CountdownClockTests() => _clock = new CountdownClock(_time);

    public void Dispose() => _clock.Dispose();

    [Fact]
    public void SubscriberIsUpdatedAtOnceAndAgainWhenItAskedForIt()
    {
        var updates = new List<DateTimeOffset>();
        using var subscription = _clock.Subscribe(now =>
        {
            updates.Add(now);
            return now.AddSeconds(10);
        });

        _time.Advance(TimeSpan.FromSeconds(9));
        Assert.Single(updates);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal([UsageSamples.Now, UsageSamples.Now.AddSeconds(10)], updates);
    }

    [Fact]
    public void OneTimerServesEverySubscriberAtItsOwnPace()
    {
        var (fast, slow) = (0, 0);
        using var first = _clock.Subscribe(now =>
        {
            fast++;
            return now.AddSeconds(1);
        });
        using var second = _clock.Subscribe(now =>
        {
            slow++;
            return now.AddMinutes(1);
        });

        for (var tick = 0; tick < 60; tick++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Equal((61, 2), (fast, slow));
    }

    [Fact]
    public void TimerStopsWithTheLastSubscriberAndWhenNothingChangesAnymore()
    {
        var active = _clock.Subscribe(now => now.AddSeconds(1));
        var finished = _clock.Subscribe(_ => null);
        Assert.Equal(UsageSamples.Now.AddSeconds(1), _clock.NextTick);

        active.Dispose();
        Assert.Null(_clock.NextTick);

        finished.Dispose();
        Assert.Null(_clock.NextTick);
    }

    [Fact]
    public void DisposedSubscriberIsNotCalledAgain()
    {
        var updates = 0;
        var subscription = _clock.Subscribe(now =>
        {
            updates++;
            return now.AddSeconds(1);
        });

        subscription.Dispose();
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(1, updates);
    }

    [Fact]
    public void RefreshReplacesAnEarlierDueTime()
    {
        var wait = TimeSpan.FromHours(1);
        using var subscription = _clock.Subscribe(now => now + wait);

        wait = TimeSpan.FromSeconds(2);
        subscription.Refresh();

        Assert.Equal(UsageSamples.Now.AddSeconds(2), _clock.NextTick);
    }

    [Fact]
    public void LongWaitsAreCheckedInBetweenBecauseTimersIgnoreSleep()
    {
        var updates = 0;
        using var subscription = _clock.Subscribe(now =>
        {
            updates++;
            return UsageSamples.Now.AddHours(1);
        });

        // The timer wakes after ten minutes, and the clock has jumped past the due time meanwhile.
        _time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(1, updates);
        _time.Advance(TimeSpan.FromHours(2));

        Assert.Equal(2, updates);
    }
}
