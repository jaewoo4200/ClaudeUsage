using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Notifications;

/// <summary>
/// Decides which refresh results deserve an alert, ported from the macOS
/// <c>UsageAlertPolicy</c>. Every function is pure: the caller keeps the returned state.
/// </summary>
public static class UsageAlertPolicy
{
    public const int WarningLevel = 70;
    public const int CriticalLevel = 90;

    /// <summary>
    /// How much later a reset time must be to mean a new window. Smaller moves are jitter,
    /// because some reset times are calculated from "seconds remaining".
    /// </summary>
    public static readonly TimeSpan NewWindowTolerance = TimeSpan.FromMinutes(5);

    /// <summary>A reset that happened during a longer gap is old news and is not announced.</summary>
    public static readonly TimeSpan ResetAnnouncementLimit = TimeSpan.FromHours(2);

    private const int FailuresBeforeAlert = 3;

    public static UsageAlertDecision Success(
        UsageAlertState state,
        UsageProvider provider,
        IReadOnlyList<AlertMetric> metrics,
        DateTimeOffset now,
        bool usageEnabled,
        bool resetEnabled)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(metrics);
        var prefix = CounterPrefix(provider);
        var reported = metrics.Select(metric => prefix + metric.Id).ToHashSet(StringComparer.Ordinal);
        var counters = state.Counters
            .RemoveRange(state.Counters.Keys.Where(key =>
                key.StartsWith(prefix, StringComparison.Ordinal) && !reported.Contains(key)))
            .ToBuilder();
        var alerts = new List<UsageAlert>();
        foreach (var metric in metrics)
        {
            if (!double.IsFinite(metric.Utilization) || metric.Utilization < 0)
            {
                continue;
            }

            var key = prefix + metric.Id;
            var previous = counters.GetValueOrDefault(key);
            var startedNewWindow = StartedNewWindow(previous, metric, now);
            if (resetEnabled && startedNewWindow && IsRecentReset(previous, metric, now))
            {
                alerts.Add(new UsageAlert(UsageAlertKind.Reset, metric.Title, 0));
            }

            var notifiedLevel = startedNewWindow ? 0 : previous?.NotifiedLevel ?? 0;
            var level = LevelOf(metric.Utilization);
            if (usageEnabled && level > notifiedLevel)
            {
                alerts.Add(ThresholdAlert(metric, level));
                notifiedLevel = level;
            }

            counters[key] = new UsageAlertCounter(
                metric.Utilization,
                metric.ResetsAt,
                now,
                notifiedLevel);
        }

        return new UsageAlertDecision(
            new UsageAlertState(counters.ToImmutable(), state.Failures.Remove(provider.AlertKey())),
            alerts.AsReadOnly());
    }

    /// <summary>
    /// A rejected sign-in is reported at once. Other failures need three in a row, and stay
    /// quiet when the user already knows that the sign-in expired.
    /// </summary>
    public static UsageAlertDecision Failure(
        UsageAlertState state,
        UsageProvider provider,
        bool loginRequired)
    {
        ArgumentNullException.ThrowIfNull(state);
        var previous = state.Failures.GetValueOrDefault(provider.AlertKey()) ?? new UsageAlertFailure();
        var count = Math.Min(FailuresBeforeAlert, previous.Count + 1);
        var reportsLogin = loginRequired && !previous.NotifiedLogin;
        var reportsConnection = !loginRequired
            && count >= FailuresBeforeAlert
            && !previous.NotifiedConnection
            && !previous.NotifiedLogin;
        var failure = new UsageAlertFailure(
            count,
            previous.NotifiedConnection || reportsConnection,
            previous.NotifiedLogin || reportsLogin);
        IReadOnlyList<UsageAlert> alerts = (reportsLogin, reportsConnection) switch
        {
            (true, _) => [new UsageAlert(UsageAlertKind.Login, string.Empty, 0)],
            (_, true) => [new UsageAlert(UsageAlertKind.Connection, string.Empty, 0)],
            _ => [],
        };
        return new UsageAlertDecision(
            state with { Failures = state.Failures.SetItem(provider.AlertKey(), failure) },
            alerts);
    }

    /// <returns>The same instance when nothing was remembered about the provider.</returns>
    public static UsageAlertState Forget(UsageAlertState state, UsageProvider provider)
    {
        ArgumentNullException.ThrowIfNull(state);
        var prefix = CounterPrefix(provider);
        var counters = state.Counters.RemoveRange(
            state.Counters.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)));
        var failures = state.Failures.Remove(provider.AlertKey());
        return ReferenceEquals(counters, state.Counters) && ReferenceEquals(failures, state.Failures)
            ? state
            : new UsageAlertState(counters, failures);
    }

    private static string CounterPrefix(UsageProvider provider) => provider.AlertKey() + "/";

    private static int LevelOf(double utilization) => utilization switch
    {
        >= CriticalLevel => CriticalLevel,
        >= WarningLevel => WarningLevel,
        _ => 0,
    };

    // A passed reset time proves nothing on its own: the server has to report a later one.
    private static bool StartedNewWindow(
        UsageAlertCounter? previous,
        AlertMetric metric,
        DateTimeOffset now) =>
        previous?.ResetsAt is { } oldReset
        && metric.ResetsAt is { } newReset
        && newReset - oldReset > NewWindowTolerance
        && (oldReset <= now || metric.Utilization < previous.Utilization);

    private static bool IsRecentReset(
        UsageAlertCounter? previous,
        AlertMetric metric,
        DateTimeOffset now) =>
        previous is { Utilization: > 0 }
        && metric.Utilization < previous.Utilization
        && now - previous.ObservedAt < ResetAnnouncementLimit;

    private static UsageAlert ThresholdAlert(AlertMetric metric, int level) => new(
        level == CriticalLevel ? UsageAlertKind.Critical : UsageAlertKind.Warning,
        metric.Title,
        (int)Math.Round(Math.Min(100, metric.Utilization), MidpointRounding.AwayFromZero));
}
