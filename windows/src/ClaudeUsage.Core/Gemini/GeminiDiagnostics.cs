using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Gemini;

/// <summary>How an automatic reconnect ended. Names are written to disk, so keep them.</summary>
public enum GeminiRecoveryOutcome
{
    /// <summary>Written before the read. Seeing it later means the app closed half way.</summary>
    Started,
    Succeeded,
    AccessDenied,
    NoSession,
    ReadFailed,
    TimedOut,
    ReaderBusy,
    AuthRejected,
    RequestRejected,
    ResponseChanged,
    NoLimits,
    Network,
    RateLimited,
    Keychain,
    Cancelled,
}

/// <summary>Only a time and a known outcome, never a credential or a server's words.</summary>
public sealed record GeminiRecoveryAttempt(DateTimeOffset StartedAt, GeminiRecoveryOutcome Outcome);

/// <summary>When the current run of failed readings began, and what the first one was.</summary>
/// <param name="ObservedAt">Time of the first failure of its kind.</param>
/// <param name="Error">What went wrong.</param>
/// <param name="RecoveryConfigured">An approval for automatic reconnection was stored.</param>
/// <param name="RecoveryScopeVerified">That approval belongs to the saved session.</param>
public sealed record GeminiRefreshFailure(
    DateTimeOffset ObservedAt,
    GeminiUsageError Error,
    bool RecoveryConfigured,
    bool RecoveryScopeVerified)
{
    public bool HasSameCauseAs(GeminiRefreshFailure? other) =>
        other is not null && this == other with { ObservedAt = ObservedAt };
}
