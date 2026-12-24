using ClaudeUsage.Windows.Views.Flyout;

namespace ClaudeUsage.Windows.Tests;

public sealed class ClosingPressTests
{
    private readonly ManualTimeProvider _time = new(UsageSamples.Now);
    private bool _isButtonDown;

    [Fact]
    public void NothingIsGoingOnBeforeTheFlyoutClosed() =>
        Assert.False(new ClosingPress(_time, () => true).IsGoingOn);

    [Fact]
    public void TheClickThatClosedTheFlyoutIsRecognisedForAMoment()
    {
        var press = new ClosingPress(_time, () => _isButtonDown);

        press.Begin();
        Assert.True(press.IsGoingOn);

        _time.Advance(TimeSpan.FromMilliseconds(300));
        Assert.False(press.IsGoingOn);
    }

    [Fact]
    public void SettingTheClockBackDoesNotKeepTheTrayIconDeaf()
    {
        var press = new ClosingPress(_time, () => _isButtonDown);
        press.Begin();

        _time.SetClockBack(TimeSpan.FromHours(1));
        _time.Advance(TimeSpan.FromMilliseconds(300));

        Assert.False(press.IsGoingOn);
    }

    [Fact]
    public void ALongPressCountsUntilTheButtonIsUp() => WpfTestHost.Run(() =>
    {
        _isButtonDown = true;
        var press = new ClosingPress(_time, () => _isButtonDown);
        press.Begin();
        for (var step = 0; step < 20; step++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(200));
            press.Follow();
        }

        Assert.True(press.IsGoingOn);
        _isButtonDown = false;
        press.Follow();
        Assert.True(press.IsGoingOn);
        _time.Advance(TimeSpan.FromMilliseconds(300));
        Assert.False(press.IsGoingOn);
        press.Stop();
    });
}
