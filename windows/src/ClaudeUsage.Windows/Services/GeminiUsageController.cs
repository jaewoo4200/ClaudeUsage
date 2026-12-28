using System.ComponentModel;
using System.Diagnostics;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Turns what <see cref="GeminiConnectionManager"/> reports into the state the app shows, ported
/// from the Gemini part of the macOS <c>UsageViewModel</c>. A failed reading keeps the last
/// numbers and is never shown as zero.
/// </summary>
/// <remarks>Create and call it on the UI thread: awaits return there.</remarks>
public sealed class GeminiUsageController : IGeminiUsageRefresher, IGeminiConnection, IDisposable
{
    /// <summary>The wait after Google limited the requests.</summary>
    public static readonly TimeSpan RateLimitBackOff = TimeSpan.FromMinutes(5);

    private readonly UsageStore _store;
    private readonly AppSettings _settings;
    private readonly GeminiConnectionManager _connection;
    private readonly IUsageAlerts _alerts;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _lifetime = new();
    private object _generation = new();
    private DateTimeOffset? _retryAfter;
    private Task? _running;
    private Details _announced;
    private bool _isDisposed;

    public GeminiUsageController(
        UsageStore store,
        GeminiConnectionManager connection,
        IUsageAlerts alerts,
        TimeProvider? time = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _alerts = alerts ?? throw new ArgumentNullException(nameof(alerts));
        _settings = store.Settings;
        _time = time ?? TimeProvider.System;
        _announced = CurrentDetails;
        _settings.PropertyChanged += OnSettingsChanged;
    }

    public event EventHandler? Changed;

    public GeminiRecoverySource? RecoverySource => _connection.RecoverySource;

    public string? RecoveryAttemptSummary => _connection.RecoveryAttempt is { } attempt
        ? GeminiMessages.Summary(attempt, _settings.Language, _time.LocalTimeZone)
        : null;

    public string? RefreshFailureSummary => _connection.RefreshFailure is { } failure
        ? GeminiMessages.Summary(failure, _settings.Language, _time.LocalTimeZone)
        : null;

    private Details CurrentDetails => new(
        _connection.RecoverySource,
        _connection.RecoveryAttempt,
        _connection.RefreshFailure);

    /// <summary>
    /// Reads Gemini unless it is hidden or paused. A call during a running reading waits for that
    /// one, so a renewal is neither repeated nor cancelled. Never throws.
    /// </summary>
    public Task RefreshIfShownAsync()
    {
        if (_isDisposed || !_settings.GeminiVisible)
        {
            return Task.CompletedTask;
        }

        if (_running is { IsCompleted: false })
        {
            return _running;
        }

        if (_connection.IsFetching || _retryAfter > _time.GetUtcNow())
        {
            return Task.CompletedTask;
        }

        _running = RefreshSafelyAsync();
        return _running;
    }

    public async Task ConnectAsync(
        string cookieHeader,
        int accountIndex,
        GeminiRecoverySource? recoverySource,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        var generation = _generation = new object();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            _lifetime.Token,
            cancellationToken);
        var result = await _connection.ConnectAsync(
            cookieHeader,
            accountIndex,
            recoverySource,
            linked.Token);
        if (!ReferenceEquals(generation, _generation))
        {
            throw new OperationCanceledException();
        }

        ShowLoaded(result.Usage);
        _settings.SetProviderVisible(UsageProvider.Gemini, true);
        RaiseIfChanged();
    }

    public void DisableRecovery()
    {
        _generation = new object();
        var isRevoked = _connection.DisableRecovery();
        _retryAfter = null;
        if (!isRevoked)
        {
            // Going on would use an approval that may come back with the next start of the app.
            _retryAfter = DateTimeOffset.MaxValue;
            _store.Gemini = FailedState(
                _store.Gemini.Usage,
                GeminiMessages.RemoveFailedKey,
                loginRequired: false);
        }
        else if (_store.Gemini.Status == ProviderStatus.Reconnecting)
        {
            _store.Gemini = _store.Gemini.Usage is { } usage
                ? FailedState(usage, GeminiMessages.KeyOf(GeminiUsageError.AuthExpired), loginRequired: true)
                : ProviderState<GeminiUsageData>.NeedsLogin;
        }

        RaiseIfChanged();
    }

    public bool Disconnect()
    {
        _generation = new object();
        var isCleared = _connection.Disconnect();
        _retryAfter = isCleared ? null : DateTimeOffset.MaxValue;
        _store.Gemini = isCleared
            ? ProviderState<GeminiUsageData>.NeedsLogin
            : FailedState(cached: null, GeminiMessages.RemoveFailedKey, loginRequired: false);
        _store.GeminiUpdatedAt = null;
        _alerts.Forget(UsageProvider.Gemini);
        RaiseIfChanged();
        return isCleared;
    }

    /// <summary>Stops a running request. Call it only when the app closes.</summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _settings.PropertyChanged -= OnSettingsChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private async Task RefreshSafelyAsync()
    {
        try
        {
            await RefreshAsync();
        }
        catch (Exception exception)
        {
            // Known failures are already on screen. Anything else must not stop the caller's timer.
            Debug.WriteLine($"Gemini refresh failed: {exception.GetType().Name}");
        }
    }

    private async Task RefreshAsync()
    {
        var generation = _generation;
        var cancellationToken = _lifetime.Token;
        var previous = _store.Gemini;
        var cached = previous.Usage;
        var hasStartedRecovery = false;
        if (previous.Status == ProviderStatus.NeedsLogin)
        {
            _store.Gemini = ProviderState<GeminiUsageData>.Loading;
        }

        try
        {
            var result = await _connection.FetchAsync(
                () => _settings.GeminiVisible,
                () =>
                {
                    hasStartedRecovery = true;
                    _store.Gemini = new ProviderState<GeminiUsageData>(ProviderStatus.Reconnecting, cached);
                    RaiseIfChanged();
                },
                cancellationToken);
            if (IsWanted(generation))
            {
                await ApplyResultAsync(result);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped on purpose, or replaced by a newer connection that sets its own state.
        }
        catch (Exception exception) when (IsWanted(generation))
        {
            await ApplyFailureAsync(exception, cached);
        }
        finally
        {
            if (hasStartedRecovery
                && ReferenceEquals(generation, _generation)
                && _store.Gemini.Status == ProviderStatus.Reconnecting)
            {
                _store.Gemini = cached is null
                    ? previous
                    : FailedState(cached, GeminiMessages.RefreshInterruptedKey, loginRequired: false);
            }

            RaiseIfChanged();
        }
    }

    private async Task ApplyResultAsync(GeminiUsageFetch? result)
    {
        if (result is null)
        {
            _store.Gemini = ProviderState<GeminiUsageData>.NeedsLogin;
            _store.GeminiUpdatedAt = null;
            return;
        }

        ShowLoaded(result.Usage);
        await ReportAsync(() => _alerts.LoadedAsync(
            UsageProvider.Gemini,
            _store.MetricsFor(UsageProvider.Gemini)));
    }

    private async Task ApplyFailureAsync(Exception exception, GeminiUsageData? cached)
    {
        var failure = exception as GeminiUsageException
            ?? new GeminiUsageException(GeminiUsageError.Network, exception);
        _retryAfter = failure.Error switch
        {
            GeminiUsageError.RateLimited => _time.GetUtcNow() + RateLimitBackOff,
            GeminiUsageError.AutomaticReconnectNeedsAction =>
                (_connection.RecoverySource?.LastAttemptAt ?? _time.GetUtcNow())
                + GeminiConnectionManager.RecoveryCooldown,
            _ => _retryAfter,
        };
        _store.Gemini = FailedState(cached, GeminiMessages.KeyOf(failure.Error), failure.LoginRequired);
        await ReportAsync(() => _alerts.FailedAsync(UsageProvider.Gemini, failure.LoginRequired));
    }

    /// <summary>A notification that Windows refuses must not change what the reading says.</summary>
    private static async Task ReportAsync(Func<Task> report)
    {
        try
        {
            await report();
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Gemini alert failed: {exception.GetType().Name}");
        }
    }

    private void ShowLoaded(GeminiUsageData usage)
    {
        _retryAfter = null;
        _store.Gemini = ProviderState<GeminiUsageData>.Loaded(usage);
        _store.GeminiUpdatedAt = _time.GetLocalNow();
    }

    /// <summary>Older numbers stay visible and are marked as old.</summary>
    private static ProviderState<GeminiUsageData> FailedState(
        GeminiUsageData? cached,
        string messageKey,
        bool loginRequired)
    {
        var message = new LocalizedMessage(messageKey);
        return cached is null
            ? ProviderState<GeminiUsageData>.Failed(message)
            : new ProviderState<GeminiUsageData>(ProviderStatus.Stale, cached, message, loginRequired);
    }

    private bool IsWanted(object generation) =>
        !_isDisposed && _settings.GeminiVisible && ReferenceEquals(generation, _generation);

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The two summaries are written in the app language.
        if (e.PropertyName == nameof(AppSettings.Language))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RaiseIfChanged()
    {
        var current = CurrentDetails;
        if (current == _announced)
        {
            return;
        }

        _announced = current;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private readonly record struct Details(
        GeminiRecoverySource? Source,
        GeminiRecoveryAttempt? Attempt,
        GeminiRefreshFailure? Failure);
}
