using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Notifications;

namespace ClaudeUsage.Core.Tests;

public sealed class UsageAlertPolicyTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private UsageAlertState _state = UsageAlertState.Empty;

    [Fact]
    public void ThresholdsAreIndependentForEachProvider()
    {
        var reset = Now.AddMinutes(30);

        Assert.Empty(Observe(69, reset));
        Assert.Equal([UsageAlertKind.Warning], Kinds(Observe(70, reset)));
        Assert.Empty(Observe(80, reset));
        Assert.Equal([UsageAlertKind.Critical], Kinds(Observe(92, reset)));
        Assert.Empty(Observe(100, reset));
        Assert.Equal([UsageAlertKind.Critical], Kinds(Observe(95, reset, UsageProvider.Codex)));
    }

    [Fact]
    public void ConfirmedResetRearmsWarningsAndNeverSchedulesFromCountdownAlone()
    {
        var expired = Now.AddSeconds(-5);
        _ = Observe(95, expired, at: Now.AddMinutes(-1));

        Assert.Empty(Observe(95, expired));

        var reset = Now.AddHours(5);
        Assert.Equal([UsageAlertKind.Reset], Kinds(Observe(1, reset)));
        Assert.Equal([UsageAlertKind.Warning], Kinds(Observe(71, reset)));
    }

    [Fact]
    public void ResetAfterLongOfflineGapIsNotAnnouncedAsRecent()
    {
        _ = Observe(90, Now.AddSeconds(-100), UsageProvider.Codex, at: Now.AddDays(-1));

        Assert.Empty(Observe(1, Now.AddHours(5), UsageProvider.Codex));
    }

    [Fact]
    public void ResetAfterLongOfflineGapStillRearmsTheThresholds()
    {
        _ = Observe(90, Now.AddSeconds(-100), at: Now.AddDays(-1));

        Assert.Equal([UsageAlertKind.Warning], Kinds(Observe(75, Now.AddHours(5))));
    }

    [Fact]
    public void DisabledWarningDoesNotConsumeThresholdAndForgetRemovesProvider()
    {
        Assert.Empty(Observe(90, null, usageEnabled: false, resetEnabled: false));

        Assert.Equal(
            [UsageAlertKind.Critical],
            Kinds(Observe(90, null, usageEnabled: true, resetEnabled: false)));

        _ = Fail(UsageProvider.Claude, loginRequired: false);
        _state = UsageAlertPolicy.Forget(_state, UsageProvider.Claude);
        Assert.Empty(_state.Counters);
        Assert.Empty(_state.Failures);
    }

    [Fact]
    public void TransientFailureRequiresThreeAttemptsAndRecoveryRearms()
    {
        Assert.Empty(Fail(UsageProvider.Codex, loginRequired: false));
        Assert.Empty(Fail(UsageProvider.Codex, loginRequired: false));
        Assert.Equal([UsageAlertKind.Connection], Kinds(Fail(UsageProvider.Codex, loginRequired: false)));
        Assert.Empty(Fail(UsageProvider.Codex, loginRequired: false));
        Assert.Equal([UsageAlertKind.Login], Kinds(Fail(UsageProvider.Codex, loginRequired: true)));
        Assert.Empty(Fail(UsageProvider.Codex, loginRequired: true));

        _ = Apply(UsageAlertPolicy.Success(
            _state, UsageProvider.Codex, [], Now, usageEnabled: false, resetEnabled: false));

        Assert.Equal([UsageAlertKind.Login], Kinds(Fail(UsageProvider.Codex, loginRequired: true)));
    }

    [Fact]
    public void LoginFailuresCountTowardsTheStreakButSilenceTheConnectionAlert()
    {
        Assert.Equal([UsageAlertKind.Login], Kinds(Fail(UsageProvider.Claude, loginRequired: true)));
        Assert.Empty(Fail(UsageProvider.Claude, loginRequired: false));
        Assert.Empty(Fail(UsageProvider.Claude, loginRequired: false));
        Assert.Empty(Fail(UsageProvider.Claude, loginRequired: false));

        Assert.Equal(new UsageAlertFailure(3, NotifiedLogin: true), _state.Failures["claude"]);
    }

    [Fact]
    public void ASuccessClearsTheFailureStreakOfItsProviderOnly()
    {
        _ = Fail(UsageProvider.Claude, loginRequired: false);
        _ = Fail(UsageProvider.Claude, loginRequired: false);
        _ = Fail(UsageProvider.Codex, loginRequired: false);

        _ = Observe(10, null);

        Assert.Equal(["codex"], _state.Failures.Keys);
        Assert.Empty(Fail(UsageProvider.Claude, loginRequired: false));
        Assert.Empty(Fail(UsageProvider.Claude, loginRequired: false));
        Assert.Equal([UsageAlertKind.Connection], Kinds(Fail(UsageProvider.Claude, loginRequired: false)));
    }

    [Fact]
    public void GeminiNotificationsStaySeparate()
    {
        _ = Apply(UsageAlertPolicy.Success(
            _state,
            UsageProvider.Gemini,
            [new AlertMetric("seven_day", "7-day", 91, null)],
            Now,
            usageEnabled: true,
            resetEnabled: true));

        Assert.True(_state.Counters.ContainsKey("gemini/seven_day"));
        Assert.False(_state.Counters.ContainsKey("claude/seven_day"));

        _state = UsageAlertPolicy.Forget(_state, UsageProvider.Gemini);
        Assert.Empty(_state.Counters);
    }

    [Theory]
    [InlineData(69.5, null, 0)]
    [InlineData(69.999, null, 0)]
    [InlineData(70.5, UsageAlertKind.Warning, 71)]
    [InlineData(72.4, UsageAlertKind.Warning, 72)]
    [InlineData(89.6, UsageAlertKind.Warning, 90)]
    [InlineData(90.0, UsageAlertKind.Critical, 90)]
    [InlineData(130.0, UsageAlertKind.Critical, 100)]
    public void ThresholdUsesTheRawValueAndTheTextTheRoundedOne(
        double utilization,
        UsageAlertKind? kind,
        int percent)
    {
        var alerts = Observe(utilization, null);

        Assert.Equal(
            kind is { } expected ? [new UsageAlert(expected, "5-hour", percent)] : [],
            alerts);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1.0)]
    public void AnImpossibleReadingIsIgnoredAndKeepsTheOldCounter(double utilization)
    {
        _ = Observe(75, null);
        var before = _state.Counters["claude/five_hour"];

        Assert.Empty(Observe(utilization, null, at: Now.AddMinutes(1)));

        Assert.Equal(before, _state.Counters["claude/five_hour"]);
    }

    [Theory]
    [InlineData(300, false)]
    [InlineData(301, true)]
    public void AResetTimeMustMoveByMoreThanFiveMinutes(int movedBySeconds, bool isNewWindow)
    {
        var oldReset = Now.AddSeconds(-1);
        _ = Observe(95, oldReset, at: Now.AddMinutes(-1));

        var alerts = Observe(1, oldReset.AddSeconds(movedBySeconds));

        Assert.Equal(isNewWindow ? [UsageAlertKind.Reset] : [], Kinds(alerts));
    }

    [Theory]
    [InlineData(7199, true)]
    [InlineData(7200, false)]
    public void AResetIsAnnouncedOnlyWithinTwoHoursOfTheLastReading(int secondsAgo, bool isAnnounced)
    {
        _ = Observe(50, Now.AddSeconds(-1), at: Now.AddSeconds(-secondsAgo));

        var alerts = Observe(1, Now.AddHours(5));

        Assert.Equal(isAnnounced ? [UsageAlertKind.Reset] : [], Kinds(alerts));
    }

    [Fact]
    public void AJumpToTheCriticalLevelCausesOneAlert()
    {
        _ = Observe(40, null);

        Assert.Equal([new UsageAlert(UsageAlertKind.Critical, "5-hour", 92)], Observe(92, null));
    }

    [Fact]
    public void FallingWithoutANewWindowDoesNotRearm()
    {
        var reset = Now.AddHours(1);
        _ = Observe(95, reset);

        Assert.Empty(Observe(60, reset));
        Assert.Empty(Observe(95, reset));
    }

    [Fact]
    public void AnUnknownResetTimeNeverStartsANewWindow()
    {
        _ = Observe(95, null);

        Assert.Empty(Observe(1, Now.AddHours(5)));
        Assert.Empty(Observe(95, null));
    }

    [Fact]
    public void AFutureResetTimeThatMovesNeedsALowerReadingToCount()
    {
        _ = Observe(72, Now.AddHours(1));

        Assert.Empty(Observe(72, Now.AddHours(3)));
        Assert.Equal([UsageAlertKind.Reset], Kinds(Observe(2, Now.AddHours(8))));
    }

    [Fact]
    public void OneRefreshCanReportAResetAndAWarningForTheSameLimit()
    {
        _ = Observe(95, Now.AddSeconds(-1), at: Now.AddMinutes(-1));

        Assert.Equal(
            [UsageAlertKind.Reset, UsageAlertKind.Warning],
            Kinds(Observe(71, Now.AddHours(5))));
    }

    [Fact]
    public void ResetAlertsCanBeOffWhileThresholdsStillRearm()
    {
        _ = Observe(95, Now.AddSeconds(-1), at: Now.AddMinutes(-1));

        Assert.Empty(Observe(1, Now.AddHours(5), resetEnabled: false));
        Assert.Equal([UsageAlertKind.Warning], Kinds(Observe(71, Now.AddHours(5), resetEnabled: false)));
    }

    [Fact]
    public void ALimitThatIsNoLongerReportedIsForgotten()
    {
        _ = Observe(95, null, UsageProvider.Codex);
        _ = Observe(95, null);

        _ = Apply(UsageAlertPolicy.Success(
            _state,
            UsageProvider.Claude,
            [new AlertMetric("seven_day", "7-day", 10, null)],
            Now,
            usageEnabled: true,
            resetEnabled: true));

        Assert.Equal(
            ["claude/seven_day", "codex/five_hour"],
            _state.Counters.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ForgettingAnUnknownProviderReturnsTheSameState()
    {
        _ = Observe(95, null);

        Assert.Same(_state, UsageAlertPolicy.Forget(_state, UsageProvider.Gemini));
    }

    private IReadOnlyList<UsageAlert> Observe(
        double utilization,
        DateTimeOffset? reset,
        UsageProvider provider = UsageProvider.Claude,
        DateTimeOffset? at = null,
        bool usageEnabled = true,
        bool resetEnabled = true) =>
        Apply(UsageAlertPolicy.Success(
            _state,
            provider,
            [new AlertMetric("five_hour", "5-hour", utilization, reset)],
            at ?? Now,
            usageEnabled,
            resetEnabled));

    private IReadOnlyList<UsageAlert> Fail(UsageProvider provider, bool loginRequired) =>
        Apply(UsageAlertPolicy.Failure(_state, provider, loginRequired));

    private IReadOnlyList<UsageAlert> Apply(UsageAlertDecision decision)
    {
        _state = decision.State;
        return decision.Alerts;
    }

    private static UsageAlertKind[] Kinds(IEnumerable<UsageAlert> alerts) =>
        [.. alerts.Select(alert => alert.Kind)];
}
