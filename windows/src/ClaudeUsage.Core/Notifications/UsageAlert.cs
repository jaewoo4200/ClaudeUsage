using System.Collections.Immutable;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Notifications;

public enum UsageAlertKind
{
    Warning,
    Critical,
    Reset,
    Login,
    Connection,
}

/// <param name="Kind">What happened.</param>
/// <param name="Metric">Display title of the limit. Empty for login and connection alerts.</param>
/// <param name="Utilization">Whole percent, at most 100. Zero for every kind but warning and critical.</param>
public sealed record UsageAlert(UsageAlertKind Kind, string Metric, int Utilization);

/// <summary>One limit as a refresh reported it. The title may be localized; the id is stable.</summary>
public sealed record AlertMetric(string Id, string Title, double Utilization, DateTimeOffset? ResetsAt);

/// <summary>The last reading of one limit and the highest level the user was told about.</summary>
public sealed record UsageAlertCounter(
    double Utilization,
    DateTimeOffset? ResetsAt,
    DateTimeOffset ObservedAt,
    int NotifiedLevel);

/// <summary>Failures in a row, and which alerts this streak has already caused.</summary>
public sealed record UsageAlertFailure(
    int Count = 0,
    bool NotifiedConnection = false,
    bool NotifiedLogin = false);

/// <summary>
/// Everything the policy remembers. Only the last reading is kept, not a usage history.
/// Counter keys are <c>provider/metric</c>, failure keys are <c>provider</c>.
/// </summary>
public sealed record UsageAlertState(
    ImmutableDictionary<string, UsageAlertCounter> Counters,
    ImmutableDictionary<string, UsageAlertFailure> Failures)
{
    public static UsageAlertState Empty { get; } = new(
        ImmutableDictionary<string, UsageAlertCounter>.Empty,
        ImmutableDictionary<string, UsageAlertFailure>.Empty);
}

/// <summary>The alerts one refresh causes and the state to continue with.</summary>
public sealed record UsageAlertDecision(UsageAlertState State, IReadOnlyList<UsageAlert> Alerts);

public static class AlertProviderNames
{
    /// <summary>The name used in stored keys and notification ids.</summary>
    public static string AlertKey(this UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => "claude",
        UsageProvider.Codex => "codex",
        UsageProvider.Gemini => "gemini",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>The product name shown as the notification title. It is not translated.</summary>
    public static string AlertTitle(this UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => "Claude",
        UsageProvider.Codex => "Codex",
        UsageProvider.Gemini => "Gemini",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };
}
