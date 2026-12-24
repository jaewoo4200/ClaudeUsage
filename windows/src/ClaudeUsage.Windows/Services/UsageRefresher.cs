using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>The parts <see cref="UsageRefresher"/> drives.</summary>
public sealed record UsageRefresherServices(
    IClaudeUsageSource Claude,
    ICodexUsageSource Codex,
    IGeminiUsageRefresher Gemini,
    ILocalUsageCollector LocalUsage,
    IUsageHistoryRecorder History,
    IUsageAlerts Alerts);

/// <summary>
/// Refreshes every visible service once a minute and writes the results to
/// <see cref="UsageStore"/>, ported from the fetch half of the macOS <c>UsageViewModel</c>.
/// </summary>
/// <remarks>
/// Create and call it on the UI thread: awaits return there, so the store is only written from
/// one thread. A manual refresh replaces a running one; the timer skips its turn instead.
/// </remarks>
public sealed class UsageRefresher : IDisposable
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(1);

    private readonly UsageStore _store;
    private readonly AppSettings _settings;
    private readonly UsageRefresherServices _services;
    private readonly TimeProvider _time;
    private readonly TimeSpan _interval;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _active;
    private bool _isSigningOutClaude;
    private bool _isStarted;
    private bool _isDisposed;

    public UsageRefresher(
        UsageStore store,
        UsageRefresherServices services,
        TimeProvider? time = null,
        TimeSpan? interval = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _settings = store.Settings;
        _time = time ?? TimeProvider.System;
        _interval = interval ?? DefaultInterval;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(_interval, TimeSpan.Zero, nameof(interval));
        _services.History.SetEnabled(_settings.UsageHistoryEnabled);
        _settings.PropertyChanged += OnSettingsChanged;
    }

    /// <summary>Reads everything now, then again one interval after each refresh ends.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_isStarted)
        {
            return;
        }

        _isStarted = true;
        _ = RunAsync(_lifetime.Token);
    }

    /// <summary>Reads everything now and replaces a refresh that is still running. Never throws.</summary>
    public Task RefreshAsync()
    {
        if (_isDisposed)
        {
            return Task.CompletedTask;
        }

        _active?.Cancel();
        return RefreshOnceAsync();
    }

    /// <summary>Call after a new Claude session was saved.</summary>
    public Task ClaudeSignedInAsync()
    {
        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        return RefreshAsync();
    }

    /// <summary>Removes the saved Claude session. The caller reports a failure to delete it.</summary>
    /// <exception cref="System.IO.IOException">The session file could not be removed.</exception>
    public async Task SignOutClaudeAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _isSigningOutClaude = true;
        _active?.Cancel();
        try
        {
            await _services.Claude.LogoutAsync(cancellationToken);
            _services.Alerts.Forget(UsageProvider.Claude);
            _store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
            _store.ClaudeUpdatedAt = null;
        }
        finally
        {
            _isSigningOutClaude = false;
            _ = RefreshAsync();
        }
    }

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

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = ShowMissingCodexAsync(cancellationToken);
            _store.Claude = await _services.Claude.HasSessionAsync(cancellationToken)
                ? ProviderState<ClaudeAccountSnapshot>.Loading
                : ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
            while (!cancellationToken.IsCancellationRequested)
            {
                if (_active is null)
                {
                    await RefreshOnceAsync();
                }

                await Task.Delay(_interval, _time, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing.
        }
    }

    /// <summary>
    /// Nothing waits for this search, because a folder on PATH that does not answer can hold it up.
    /// The first reading may therefore arrive before it.
    /// </summary>
    private async Task ShowMissingCodexAsync(CancellationToken cancellationToken)
    {
        var isAvailable = await Task.Run(() => _services.Codex.IsAvailable, cancellationToken)
            .WaitAsync(cancellationToken);
        if (!isAvailable && _store.Codex.Status == ProviderStatus.Loading)
        {
            _store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
        }
    }

    private async Task RefreshOnceAsync()
    {
        using var refresh = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var cancellationToken = refresh.Token;
        _active = refresh;

        // .NET keeps the zone it saw first. Without this the app stays in it after the user travels.
        TimeZoneInfo.ClearCachedData();
        _store.IsRefreshing = true;
        try
        {
            await RefreshProvidersAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // A newer refresh took over, or the app is closing.
        }
        catch (Exception exception)
        {
            // Each service reports its own failures. Anything else must not stop the timer.
            Debug.WriteLine($"Usage refresh failed: {exception.GetType().Name}");
        }
        finally
        {
            if (ReferenceEquals(_active, refresh))
            {
                _active = null;
                _store.IsRefreshing = false;
            }
        }
    }

    private async Task RefreshProvidersAsync(CancellationToken cancellationToken)
    {
        var recordsHistory = _settings.UsageHistoryEnabled;
        var gemini = _settings.GeminiVisible
            ? _services.Gemini.RefreshIfShownAsync()
            : Task.CompletedTask;
        await Task.WhenAll(
            RefreshClaudeAsync(cancellationToken),
            RefreshCodexAsync(cancellationToken),
            CollectLocalUsageAsync(recordsHistory, cancellationToken));

        // A second sample within five minutes is dropped, so the only one waits for every service.
        await gemini.WaitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!recordsHistory)
        {
            return;
        }

        await _services.History.RecordAsync(
            _store.HistorySnapshot(),
            _time.GetLocalNow(),
            cancellationToken);
        _store.NotifyChanged();
    }

    private async Task RefreshClaudeAsync(CancellationToken cancellationToken)
    {
        if (!_settings.ClaudeVisible || _isSigningOutClaude)
        {
            return;
        }

        try
        {
            var snapshot = await _services.Claude.FetchSnapshotAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(snapshot);
            _store.ClaudeUpdatedAt = _time.GetLocalNow();
            await _services.Alerts.LoadedAsync(
                UsageProvider.Claude,
                _store.MetricsFor(UsageProvider.Claude));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ApplyClaudeFailureAsync(exception);
        }
    }

    private async Task ApplyClaudeFailureAsync(Exception exception)
    {
        var kind = (exception as ClaudeUsageException)?.Kind ?? ClaudeUsageErrorKind.Network;
        if (kind is ClaudeUsageErrorKind.NoCookie or ClaudeUsageErrorKind.AuthenticationExpired)
        {
            _store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
            if (kind == ClaudeUsageErrorKind.AuthenticationExpired)
            {
                await _services.Alerts.FailedAsync(UsageProvider.Claude, loginRequired: true);
            }

            return;
        }

        // A short outage keeps the last reading on screen.
        if (!_store.Claude.IsLoaded)
        {
            _store.Claude = ProviderState<ClaudeAccountSnapshot>.Failed(
                kind == ClaudeUsageErrorKind.InvalidResponse
                    ? new LocalizedMessage("decode_failed")
                    : new LocalizedMessage("network_error_prefix", exception.Message));
        }

        await _services.Alerts.FailedAsync(UsageProvider.Claude, loginRequired: false);
    }

    private async Task RefreshCodexAsync(CancellationToken cancellationToken)
    {
        if (!_settings.CodexVisible)
        {
            return;
        }

        try
        {
            var usage = await _services.Codex.FetchAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _store.Codex = ProviderState<OpenAIUsageData>.Loaded(usage);
            _store.CodexUpdatedAt = _time.GetLocalNow();
            await _services.Alerts.LoadedAsync(
                UsageProvider.Codex,
                _store.MetricsFor(UsageProvider.Codex));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ApplyCodexFailureAsync(exception);
        }
    }

    private async Task ApplyCodexFailureAsync(Exception exception)
    {
        var kind = (exception as CodexRpcException)?.Kind;
        if (kind == CodexRpcErrorKind.Unavailable)
        {
            _store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
            return;
        }

        var loginRequired = kind == CodexRpcErrorKind.AuthenticationRequired;
        if (loginRequired)
        {
            _store.Codex = ProviderState<OpenAIUsageData>.Failed(
                new LocalizedMessage("openai_session_expired"));
        }
        else if (!_store.Codex.IsLoaded)
        {
            _store.Codex = ProviderState<OpenAIUsageData>.Failed(
                exception is JsonException || kind == CodexRpcErrorKind.Protocol
                    ? new LocalizedMessage("openai_decode_failed")
                    : new LocalizedMessage("network_error_prefix", exception.Message));
        }

        await _services.Alerts.FailedAsync(UsageProvider.Codex, loginRequired);
    }

    private async Task CollectLocalUsageAsync(bool isEnabled, CancellationToken cancellationToken)
    {
        var reading = await _services.LocalUsage.CollectAsync(
            isEnabled && _settings.ClaudeVisible,
            isEnabled && _settings.CodexVisible,
            _time.GetLocalNow(),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        // The user may have turned either off while the logs were being read.
        _store.ClaudeLocalTokens = _settings.UsageHistoryEnabled && _settings.ClaudeVisible
            ? reading.Claude
            : null;
        _store.CodexLocalCost = _settings.UsageHistoryEnabled && _settings.CodexVisible
            ? reading.CodexCost
            : null;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.VisibleProviders):
                _services.Alerts.ForgetHiddenProviders();
                RefreshIfStarted();
                break;
            case nameof(AppSettings.UsageHistoryEnabled):
                _services.History.SetEnabled(_settings.UsageHistoryEnabled);
                if (!_settings.UsageHistoryEnabled)
                {
                    _store.ClaudeLocalTokens = null;
                    _store.CodexLocalCost = null;
                }

                RefreshIfStarted();
                break;
        }
    }

    private void RefreshIfStarted()
    {
        if (_isStarted)
        {
            _ = RefreshAsync();
        }
    }
}
