using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>Reads Claude usage with the saved session.</summary>
public interface IClaudeUsageSource
{
    /// <summary>False when there is no session, or the saved one cannot be read.</summary>
    Task<bool> HasSessionAsync(CancellationToken cancellationToken = default);

    /// <exception cref="ClaudeUsageException">Every failure except cancellation.</exception>
    Task<ClaudeAccountSnapshot> FetchSnapshotAsync(CancellationToken cancellationToken = default);

    Task LogoutAsync(CancellationToken cancellationToken = default);
}

/// <summary>Reads Codex usage through the installed Codex app or CLI.</summary>
public interface ICodexUsageSource
{
    /// <summary>True when a Codex executable was found. It may still be signed out.</summary>
    bool IsAvailable { get; }

    /// <exception cref="CodexRpcException">Codex is missing, signed out or did not answer.</exception>
    /// <exception cref="System.Text.Json.JsonException">The answer has an unknown shape.</exception>
    Task<OpenAIUsageData> FetchAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Owns the Gemini connection. It writes its own results to <see cref="UsageStore"/>, reports
/// alerts itself and never throws, because a session renewal may outlive one refresh.
/// </summary>
public interface IGeminiUsageRefresher
{
    /// <summary>
    /// Does nothing when Gemini is hidden, backing off, or already being read. A caller must not
    /// cancel it: stopping a renewal half way would block the next one for 15 minutes.
    /// </summary>
    Task RefreshIfShownAsync();
}

/// <summary>What the local Claude Code and Codex logs say about today.</summary>
public sealed record LocalUsageReading(ClaudeLocalTokenUsage? Claude, TokenCostEstimate? CodexCost)
{
    public static LocalUsageReading Empty { get; } = new(null, null);
}

/// <summary>
/// Reads local logs at most every five minutes, and again when the local day changes. The two
/// sources are throttled separately. Turning one off forgets when it was last read.
/// </summary>
public interface ILocalUsageCollector
{
    Task<LocalUsageReading> CollectAsync(
        bool includeClaude,
        bool includeCodex,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}

/// <summary>Usage history on this PC. Nothing is stored while it is off.</summary>
public interface IUsageHistoryRecorder
{
    void SetEnabled(bool enabled);

    /// <summary>Stores a sample when enough time passed since the previous one.</summary>
    Task RecordAsync(
        UsageHistorySnapshot snapshot,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}

/// <summary>Turns refresh results into Windows notifications the user asked for.</summary>
public interface IUsageAlerts
{
    Task LoadedAsync(UsageProvider provider, IReadOnlyList<UsageDisplayMetric> metrics);

    /// <param name="provider">The service that could not be read.</param>
    /// <param name="loginRequired">The user has to sign in again.</param>
    Task FailedAsync(UsageProvider provider, bool loginRequired);

    /// <summary>Drops what is remembered about one service, for example after signing out.</summary>
    void Forget(UsageProvider provider);

    void ForgetHiddenProviders();
}
