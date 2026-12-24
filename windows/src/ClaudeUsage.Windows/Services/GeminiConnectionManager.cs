using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Owns the saved session and its automatic renewal. Every connect, revocation and disconnect
/// starts a new generation, and work of an older one can no longer save anything.
/// </summary>
/// <remarks>Create and call it on the UI thread: awaits return there.</remarks>
public sealed class GeminiConnectionManager
{
    /// <summary>The wait after an automatic reconnect that did not succeed.</summary>
    public static readonly TimeSpan RecoveryCooldown = TimeSpan.FromMinutes(15);

    private readonly GeminiConnectionServices _services;
    private readonly TimeProvider _time;
    private readonly GeminiSessionReader _reader;
    private object _generation = new();
    private GeminiRefreshFailure? _currentFailure;

    /// <param name="services">Storage, the usage request and the browser reader.</param>
    /// <param name="time">The clock for the cooldown and the read limit.</param>
    /// <param name="readTimeout">Replaces the limit that otherwise depends on the store.</param>
    public GeminiConnectionManager(
        GeminiConnectionServices services,
        TimeProvider? time = null,
        TimeSpan? readTimeout = null)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _time = time ?? TimeProvider.System;
        _reader = new GeminiSessionReader(services.Importer, _time, readTimeout);
    }

    /// <summary>Null until the saved session confirmed that the approval belongs to it.</summary>
    public GeminiRecoverySource? RecoverySource { get; private set; }

    public GeminiRecoveryAttempt? RecoveryAttempt => _services.Records.Current.Attempt;

    /// <summary>Kept after a later success, so the user can see what went wrong.</summary>
    public GeminiRefreshFailure? RefreshFailure => _services.Records.Current.Failure;

    public bool IsFetching { get; private set; }

    /// <summary>
    /// Checks a session with one real request and then replaces the saved one. A failure leaves
    /// the saved session and approval as they were.
    /// </summary>
    /// <exception cref="GeminiUsageException">The session was rejected or could not be saved.</exception>
    /// <exception cref="BrowserSessionException">The approval does not fit this connection.</exception>
    public async Task<GeminiUsageFetch> ConnectAsync(
        string cookie,
        int accountIndex,
        GeminiRecoverySource? source,
        CancellationToken cancellationToken = default)
    {
        var previousSource = _services.Records.Current.Source;
        Invalidate();
        var scope = new FetchScope(_generation, static () => true, static () => { }, cancellationToken);
        if (source is not null && (!source.IsValid || source.AccountIndex != accountIndex))
        {
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        }

        var session = new GeminiWebSession(cookie, accountIndex, source?.Id, source?.ScopeFingerprint);
        var result = await _services.Usage.FetchAsync(session, cancellationToken);
        EnsureCurrent(scope);
        Save(result.Session, allowInteraction: true);

        // The diagnostics describe one store and account. They say nothing about another one.
        var isSameScope = previousSource?.AccountIndex == accountIndex
            && source?.Matches(previousSource.Store, accountIndex) == true;
        var records = _services.Records.Current;
        var approved = source is null ? null : source with { LastAttemptAt = null };
        _services.Records.Save(isSameScope
            ? records with { Source = approved }
            : new GeminiConnectionRecords(approved, Attempt: null, Failure: null));
        RecoverySource = approved;
        _currentFailure = null;
        return result;
    }

    /// <summary>Takes the approval back and stops a running renewal. The saved session stays.</summary>
    /// <returns>False when the approval could not be removed from this PC.</returns>
    public bool DisableRecovery()
    {
        Invalidate();
        RecoverySource = null;
        return _services.Records.Save(_services.Records.Current with { Source = null, Attempt = null })
            || UnbindSession();
    }

    /// <summary>Takes the approval back and deletes the session and the diagnostics.</summary>
    /// <returns>False when the session could not be deleted. The approval is gone either way.</returns>
    public bool Disconnect()
    {
        Invalidate();
        RecoverySource = null;
        _currentFailure = null;
        var isRevoked = _services.Records.Save(GeminiConnectionRecords.Empty);
        if (_services.Sessions.Clear())
        {
            return true;
        }

        if (!isRevoked)
        {
            UnbindSession();
        }

        return false;
    }

    /// <summary>
    /// Reads usage with the saved session. When Google says it expired, the approved store is
    /// read once and the new session replaces the old one after it worked.
    /// </summary>
    /// <returns>Null when nothing is connected or the service is hidden.</returns>
    /// <exception cref="OperationCanceledException">Stopped, replaced or already running.</exception>
    /// <exception cref="GeminiUsageException">Every other failure.</exception>
    public async Task<GeminiUsageFetch?> FetchAsync(
        Func<bool> isEnabled,
        Action? onRecoveryStarted = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(isEnabled);
        if (!isEnabled())
        {
            return null;
        }

        if (IsFetching)
        {
            throw new OperationCanceledException();
        }

        IsFetching = true;
        var scope = new FetchScope(
            _generation,
            isEnabled,
            onRecoveryStarted ?? (static () => { }),
            cancellationToken);
        try
        {
            var result = await FetchCurrentAsync(scope);
            _currentFailure = null;
            return result;
        }
        catch (Exception exception) when (exception is not OperationCanceledException && IsCurrent(scope))
        {
            RecordFailure((exception as GeminiUsageException)?.Error ?? GeminiUsageError.Network);
            throw;
        }
        finally
        {
            IsFetching = false;
        }
    }

    private async Task<GeminiUsageFetch?> FetchCurrentAsync(FetchScope scope)
    {
        if (_services.Sessions.Load() is not { } session)
        {
            RecoverySource = null;
            return _services.Records.Current.Source is null
                ? null
                : throw new GeminiUsageException(GeminiUsageError.StoredSessionMissing);
        }

        RecoverySource = MatchingSource(session);
        GeminiUsageFetch result;
        try
        {
            result = await _services.Usage.FetchAsync(session, scope.Cancellation);
        }
        catch (GeminiUsageException exception) when (exception.Error == GeminiUsageError.AuthExpired)
        {
            EnsureCurrent(scope);
            return await RecoverAsync(session, scope);
        }

        EnsureCurrent(scope);
        if (result.Session != session)
        {
            Save(result.Session, allowInteraction: false);
        }

        ClearCooldown(result.Session);
        return result;
    }

    private async Task<GeminiUsageFetch> RecoverAsync(GeminiWebSession expired, FetchScope scope)
    {
        if (MatchingSource(expired) is not { } source)
        {
            throw new GeminiUsageException(GeminiUsageError.AuthExpired);
        }

        var now = _time.GetUtcNow();
        if (now - source.LastAttemptAt < RecoveryCooldown)
        {
            throw new GeminiUsageException(GeminiUsageError.AutomaticReconnectNeedsAction);
        }

        // Written before the read, so a crash or restart cannot turn into a read every minute.
        RecoverySource = source with { LastAttemptAt = now };
        _services.Records.Save(_services.Records.Current with
        {
            Source = RecoverySource,
            Attempt = new GeminiRecoveryAttempt(now, GeminiRecoveryOutcome.Started),
        });
        scope.OnRecoveryStarted();
        try
        {
            var result = await RenewAsync(expired, source, scope);
            RecordAttempt(now, GeminiRecoveryOutcome.Succeeded);
            return result;
        }
        catch (Exception exception)
        {
            // Late work must not describe a connection that was replaced or taken back.
            if (ReferenceEquals(_generation, scope.Generation))
            {
                RecordAttempt(now, OutcomeOf(exception));
            }

            if (exception is OperationCanceledException
                or GeminiUsageException
                {
                    Error: GeminiUsageError.RateLimited or GeminiUsageError.Network or GeminiUsageError.Keychain,
                })
            {
                throw;
            }

            throw new GeminiUsageException(GeminiUsageError.AutomaticReconnectNeedsAction, exception);
        }
    }

    private async Task<GeminiUsageFetch> RenewAsync(
        GeminiWebSession expired,
        GeminiRecoverySource source,
        FetchScope scope)
    {
        EnsureCurrent(scope);
        var cookie = await _reader.ReadAsync(source, scope.Cancellation);
        EnsureStillApproved(expired, source, scope);
        var fresh = new GeminiWebSession(cookie, source.AccountIndex, source.Id, source.ScopeFingerprint);
        var result = await _services.Usage.FetchAsync(fresh, scope.Cancellation);
        EnsureStillApproved(expired, source, scope);
        Save(result.Session, allowInteraction: false);
        ClearCooldown(result.Session);
        return result;
    }

    private void RecordAttempt(DateTimeOffset startedAt, GeminiRecoveryOutcome outcome) =>
        _services.Records.Save(_services.Records.Current with
        {
            Attempt = new GeminiRecoveryAttempt(startedAt, outcome),
        });

    /// <summary>Writes once when a run of failures begins or changes, not once a minute.</summary>
    private void RecordFailure(GeminiUsageError error)
    {
        var records = _services.Records.Current;
        var failure = new GeminiRefreshFailure(
            _time.GetUtcNow(),
            error,
            RecoveryConfigured: records.Source is not null,
            RecoveryScopeVerified: records.Source is { } source
                && source.ScopeFingerprint == RecoverySource?.ScopeFingerprint);
        if (!failure.HasSameCauseAs(_currentFailure))
        {
            _services.Records.Save(records with { Failure = failure });
        }

        _currentFailure = failure;
    }

    private static GeminiRecoveryOutcome OutcomeOf(Exception exception) => exception switch
    {
        OperationCanceledException => GeminiRecoveryOutcome.Cancelled,
        GeminiSessionReadException read => read.Outcome,
        BrowserSessionException { Error: BrowserSessionError.AccessDenied } => GeminiRecoveryOutcome.AccessDenied,
        BrowserSessionException { Error: BrowserSessionError.NoSession } => GeminiRecoveryOutcome.NoSession,
        GeminiUsageException usage => usage.Error switch
        {
            GeminiUsageError.AuthExpired => GeminiRecoveryOutcome.AuthRejected,
            GeminiUsageError.RequestRejected => GeminiRecoveryOutcome.RequestRejected,
            GeminiUsageError.ResponseChanged => GeminiRecoveryOutcome.ResponseChanged,
            GeminiUsageError.NoLimits => GeminiRecoveryOutcome.NoLimits,
            GeminiUsageError.Network => GeminiRecoveryOutcome.Network,
            GeminiUsageError.RateLimited => GeminiRecoveryOutcome.RateLimited,
            GeminiUsageError.Keychain => GeminiRecoveryOutcome.Keychain,
            _ => GeminiRecoveryOutcome.ReadFailed,
        },
        _ => GeminiRecoveryOutcome.ReadFailed,
    };

    /// <summary>The cooldown only holds back a renewal that keeps failing.</summary>
    private void ClearCooldown(GeminiWebSession session)
    {
        if (MatchingSource(session) is { LastAttemptAt: not null } source)
        {
            RecoverySource = source with { LastAttemptAt = null };
            _services.Records.Save(_services.Records.Current with { Source = RecoverySource });
        }
    }

    /// <summary>The stored approval, if it is exactly the one the session was saved with.</summary>
    private GeminiRecoverySource? MatchingSource(GeminiWebSession session) =>
        _services.Records.Current.Source is { IsValid: true } source
        && source.Id == session.RecoveryId
        && source.AccountIndex == session.AccountIndex
        && source.ScopeFingerprint == session.RecoveryScope
            ? source
            : null;

    private void Save(GeminiWebSession session, bool allowInteraction)
    {
        if (!_services.Sessions.Save(session, allowInteraction))
        {
            throw new GeminiUsageException(GeminiUsageError.Keychain);
        }
    }

    /// <summary>The other half of the approval. Without it a leftover record allows nothing.</summary>
    private bool UnbindSession()
    {
        try
        {
            return _services.Sessions.Load() is not { } session
                || _services.Sessions.Save(session.WithoutRecovery(), allowInteraction: true);
        }
        catch (GeminiUsageException)
        {
            return false;
        }
    }

    private void Invalidate()
    {
        _generation = new object();
        _reader.CancelWaiting();
    }

    private bool IsCurrent(FetchScope scope) =>
        !scope.Cancellation.IsCancellationRequested
        && ReferenceEquals(_generation, scope.Generation)
        && scope.IsEnabled();

    private void EnsureCurrent(FetchScope scope)
    {
        if (!IsCurrent(scope))
        {
            throw new OperationCanceledException(scope.Cancellation);
        }
    }

    private void EnsureStillApproved(
        GeminiWebSession expired,
        GeminiRecoverySource source,
        FetchScope scope)
    {
        EnsureCurrent(scope);
        if (MatchingSource(expired)?.Id != source.Id)
        {
            throw new OperationCanceledException();
        }
    }

    /// <summary>What has to stay true for a running request to still be wanted.</summary>
    private sealed record FetchScope(
        object Generation,
        Func<bool> IsEnabled,
        Action OnRecoveryStarted,
        CancellationToken Cancellation);
}
