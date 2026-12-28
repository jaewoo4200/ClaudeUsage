using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Mirrors the view model half of the macOS <c>GeminiRecoveryTests</c>.</summary>
public sealed class GeminiUsageControllerTests
{
    private static readonly GeminiUsageData Usage = GeminiFixture.Usage;

    [Fact]
    public void OvernightFailuresKeepRetryingAndRecoverWithoutManualConnect() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var lastSuccess = app.ShowCachedUsage();
        app.Connection.Read = Denied;
        for (var minute = 0; minute < 12 * 60; minute++)
        {
            await app.Controller.RefreshIfShownAsync();
            app.Connection.Time.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(48, app.Connection.Reads.Count);
        Assert.Equal(lastSuccess, app.Store.GeminiUpdatedAt);
        Assert.Equal(GeminiRecoveryOutcome.AccessDenied, app.Connection.Attempt?.Outcome);

        app.Connection.Read = _ => Task.FromResult("SID=fresh");
        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(ProviderState<GeminiUsageData>.Loaded(Usage), app.Store.Gemini);
        Assert.Equal(app.Connection.Now, app.Store.GeminiUpdatedAt);
        Assert.Equal(49, app.Connection.Reads.Count);
        Assert.Equal(GeminiRecoveryOutcome.Succeeded, app.Connection.Attempt?.Outcome);
        Assert.Null(app.Controller.RecoverySource?.LastAttemptAt);
    });

    [Fact]
    public void KeychainReadFailurePreservesUsageAndRetriesWithoutImportOrDisconnect() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var updated = app.ShowCachedUsage();
        app.Connection.LoadError = GeminiUsageError.KeychainRead;

        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(Stale("gemini_keychain_read_error", loginRequired: false), app.Store.Gemini);
        Assert.Equal(updated, app.Store.GeminiUpdatedAt);
        Assert.Empty(app.Connection.Reads);
        Assert.Empty(app.Connection.Requests);
        Assert.NotNull(app.Connection.Session);
        Assert.NotNull(app.Connection.Source);

        app.Connection.LoadError = null;
        app.Connection.Time.Advance(TimeSpan.FromMinutes(1));
        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(ProviderState<GeminiUsageData>.Loaded(Usage), app.Store.Gemini);
        Assert.Equal(app.Connection.Now, app.Store.GeminiUpdatedAt);
    });

    [Fact]
    public void MissingSessionRecordsLossWithoutUsingPreferencesAsCredentialAuthorization() =>
        GeminiUiThread.Run(async () =>
        {
            using var app = new App();
            app.ShowCachedUsage();
            app.Connection.Session = null;

            await app.Controller.RefreshIfShownAsync();

            Assert.Equal(Stale("gemini_stored_session_missing", loginRequired: true), app.Store.Gemini);
            Assert.Equal(GeminiUsageError.StoredSessionMissing, app.Connection.Failure?.Error);
            Assert.Empty(app.Connection.Reads);
        });

    [Fact]
    public void NothingConnectedAsksForAConnectionAndForgetsTheTime() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.ShowCachedUsage();
        app.Connection.Session = null;
        app.Connection.Source = null;

        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(ProviderState<GeminiUsageData>.NeedsLogin, app.Store.Gemini);
        Assert.Null(app.Store.GeminiUpdatedAt);
        Assert.Empty(app.Alerts.Calls);
    });

    [Fact]
    public void ViewModelRetainsUsageAndTimestampUntilRecoverySucceeds() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var gate = new GeminiGate();
        app.Connection.Read = _ => gate.HoldAsync("SID=fresh");
        var updated = app.ShowCachedUsage();
        app.Connection.Time.Advance(TimeSpan.FromMinutes(5));

        var refresh = app.Controller.RefreshIfShownAsync();
        await gate.Started;
        var reconnecting = new ProviderState<GeminiUsageData>(ProviderStatus.Reconnecting, Usage);
        Assert.Equal(reconnecting, app.Store.Gemini);
        Assert.Equal("24%", app.Store.MenuValue(UsageProvider.Gemini));
        Assert.Equal(updated, app.Store.GeminiUpdatedAt);
        Assert.Null(app.Store.HistorySnapshot().GeminiFiveHour);

        var overlapping = app.Controller.RefreshIfShownAsync();
        Assert.False(overlapping.IsCompleted);
        Assert.Equal(reconnecting, app.Store.Gemini);
        Assert.Single(app.Connection.Reads);

        gate.Release();
        await Task.WhenAll(refresh, overlapping);
        Assert.Single(app.Connection.Reads);
        Assert.Equal(ProviderState<GeminiUsageData>.Loaded(Usage), app.Store.Gemini);
        Assert.Equal(app.Connection.Now, app.Store.GeminiUpdatedAt);
        Assert.Equal(24, app.Store.HistorySnapshot().GeminiFiveHour);
        Assert.Equal(["loaded Gemini five_hour"], app.Alerts.Calls);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ViewModelPreservesStaleUsageAfterFailureAndNeverFabricatesMissingData(bool hasCache) =>
        GeminiUiThread.Run(async () =>
        {
            using var app = new App();
            app.Connection.Read = Denied;
            DateTimeOffset? updated = hasCache ? app.ShowCachedUsage() : null;

            await app.Controller.RefreshIfShownAsync();

            Assert.Equal(
                hasCache
                    ? Stale("gemini_reconnect_needs_action", loginRequired: true)
                    : ProviderState<GeminiUsageData>.Failed(new LocalizedMessage("gemini_reconnect_needs_action")),
                app.Store.Gemini);
            Assert.Equal(hasCache ? "24%" : "!", app.Store.MenuValue(UsageProvider.Gemini));
            Assert.Equal(updated, app.Store.GeminiUpdatedAt);
            Assert.Null(app.Store.HistorySnapshot().GeminiFiveHour);
            Assert.Equal(["failed Gemini login"], app.Alerts.Calls);

            await app.Controller.RefreshIfShownAsync();
            Assert.Single(app.Connection.Reads);
            Assert.Single(app.Connection.Requests);
        });

    [Fact]
    public void TransientFailureKeepsNumbersWithoutRequestingLogin() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.ShowCachedUsage();
        app.Connection.FetchError = GeminiUsageError.Network;

        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(Stale("gemini_network_error", loginRequired: false), app.Store.Gemini);
        Assert.Empty(app.Connection.Reads);
        Assert.Null(app.Store.HistorySnapshot().GeminiFiveHour);
        Assert.Equal(["failed Gemini"], app.Alerts.Calls);

        app.Connection.Fetch = session => Task.FromResult(GeminiFixture.Result(session));
        await app.Controller.RefreshIfShownAsync();
        Assert.Equal(ProviderState<GeminiUsageData>.Loaded(Usage), app.Store.Gemini);
    });

    [Fact]
    public void AnUnexpectedFailureCountsAsANetworkProblem() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.Connection.Fetch = _ => throw new InvalidOperationException("text that must not be shown");

        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(
            ProviderState<GeminiUsageData>.Failed(new LocalizedMessage("gemini_network_error")),
            app.Store.Gemini);
        Assert.Equal(GeminiUsageError.Network, app.Connection.Failure?.Error);
    });

    [Fact]
    public void ARateLimitPausesReadingForFiveMinutes() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.Connection.FetchError = GeminiUsageError.RateLimited;
        await app.Controller.RefreshIfShownAsync();

        app.Connection.Time.Advance(TimeSpan.FromSeconds(299));
        await app.Controller.RefreshIfShownAsync();
        Assert.Single(app.Connection.Requests);

        app.Connection.Time.Advance(TimeSpan.FromSeconds(1));
        await app.Controller.RefreshIfShownAsync();
        Assert.Equal(2, app.Connection.Requests.Count);
    });

    [Fact]
    public void ANewConnectionEndsThePauseAndShowsGemini() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.Connection.FetchError = GeminiUsageError.RateLimited;
        await app.Controller.RefreshIfShownAsync();
        app.Store.Settings.GeminiVisible = false;
        app.Connection.FetchError = null;

        await app.Controller.ConnectAsync("SID=manual", 2, app.Connection.Source);

        Assert.True(app.Store.Settings.GeminiVisible);
        Assert.Equal(ProviderState<GeminiUsageData>.Loaded(Usage), app.Store.Gemini);
        Assert.Equal(app.Connection.Now, app.Store.GeminiUpdatedAt);
        Assert.Equal(app.Connection.Source, app.Controller.RecoverySource);
        await app.Controller.RefreshIfShownAsync();
        Assert.Equal(3, app.Connection.Requests.Count);
    });

    [Fact]
    public void ARejectedConnectionChangesNothingOnScreen() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.Store.Settings.GeminiVisible = false;
        app.ShowCachedUsage();
        var before = app.Store.Gemini;
        app.Connection.FetchError = GeminiUsageError.RequestRejected;

        var failure = await Assert.ThrowsAsync<GeminiUsageException>(
            () => app.Controller.ConnectAsync("SID=manual", 2, null));

        Assert.Equal(GeminiUsageError.RequestRejected, failure.Error);
        Assert.Equal(before, app.Store.Gemini);
        Assert.False(app.Store.Settings.GeminiVisible);
        Assert.Equal(GeminiFixture.OldCookie, app.Connection.Session?.Cookie);
    });

    [Fact]
    public void ClosingTheWindowStopsAConnectionBeforeItIsSaved() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        using var window = new CancellationTokenSource();
        var gate = new GeminiGate();
        app.Connection.Fetch = session => gate.HoldAsync(GeminiFixture.Result(session));
        var connect = app.Controller.ConnectAsync("SID=manual", 2, null, window.Token);
        await gate.Started;

        await window.CancelAsync();
        gate.Release();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => connect);
        Assert.Empty(app.Connection.Saves);
        Assert.False(app.Store.Gemini.IsLoaded);
    });

    [Fact]
    public void DisconnectDuringRecoveryClearsCachedUsageAndCannotBeUndone() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var gate = new GeminiGate();
        app.Connection.Read = _ => gate.HoldAsync("SID=late");
        app.ShowCachedUsage();
        var refresh = app.Controller.RefreshIfShownAsync();
        await gate.Started;

        Assert.True(app.Controller.Disconnect());
        gate.Release();
        await refresh;

        Assert.Equal(ProviderState<GeminiUsageData>.NeedsLogin, app.Store.Gemini);
        Assert.Null(app.Store.GeminiUpdatedAt);
        Assert.True(app.Connection.Current.IsEmpty);
        Assert.Empty(app.Connection.Saves);
        Assert.Null(app.Controller.RecoverySource);
        Assert.Null(app.Controller.RecoveryAttemptSummary);
        Assert.Null(app.Controller.RefreshFailureSummary);
        Assert.Equal(["forget Gemini"], app.Alerts.Calls);
    });

    [Fact]
    public void AFailedDisconnectStopsReadingAndSaysSo() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.ShowCachedUsage();
        app.Connection.CanClear = false;

        Assert.False(app.Controller.Disconnect());

        Assert.Equal(
            ProviderState<GeminiUsageData>.Failed(new LocalizedMessage("gemini_keychain_remove_error")),
            app.Store.Gemini);
        Assert.Null(app.Store.GeminiUpdatedAt);
        app.Connection.Time.Advance(TimeSpan.FromDays(400));
        await app.Controller.RefreshIfShownAsync();
        Assert.Empty(app.Connection.Requests);

        app.Connection.CanClear = true;
        Assert.True(app.Controller.Disconnect());
        Assert.Equal(ProviderState<GeminiUsageData>.NeedsLogin, app.Store.Gemini);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TurningRecoveryOffDuringARenewalAsksForTheLoginAgain(bool hasCache) => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var gate = new GeminiGate();
        app.Connection.Read = _ => gate.HoldAsync("SID=late");
        if (hasCache)
        {
            app.ShowCachedUsage();
        }

        var refresh = app.Controller.RefreshIfShownAsync();
        await gate.Started;

        app.Controller.DisableRecovery();
        await refresh;

        Assert.Equal(
            hasCache
                ? Stale("gemini_session_expired", loginRequired: true)
                : ProviderState<GeminiUsageData>.NeedsLogin,
            app.Store.Gemini);
        Assert.Null(app.Controller.RecoverySource);
        Assert.Null(app.Controller.RecoveryAttemptSummary);
        Assert.Equal(GeminiFixture.OldCookie, app.Connection.Session?.Cookie);
        gate.Release();
    });

    [Fact]
    public void AnApprovalThatCannotBeRemovedStopsReading() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.ShowCachedUsage();
        app.Connection.CanSave = false;
        app.Connection.CanSaveRecords = false;

        app.Controller.DisableRecovery();
        await app.Controller.RefreshIfShownAsync();

        Assert.Equal(Stale("gemini_keychain_remove_error", loginRequired: false), app.Store.Gemini);
        Assert.Empty(app.Connection.Requests);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelledRecoveryDoesNotLeaveSpinnerOrMarkCachedDataFresh(bool hasCache) =>
        GeminiUiThread.Run(async () =>
        {
            using var app = new App();
            var gate = new GeminiGate();
            app.Connection.Read = _ => gate.HoldAsync("SID=late");
            DateTimeOffset? updated = hasCache ? app.ShowCachedUsage() : null;
            var refresh = app.Controller.RefreshIfShownAsync();
            await gate.Started;

            app.Controller.Dispose();
            await refresh;
            gate.Release();
            await Task.Delay(20);

            Assert.Equal(
                hasCache
                    ? Stale("gemini_refresh_interrupted", loginRequired: false)
                    : ProviderState<GeminiUsageData>.NeedsLogin,
                app.Store.Gemini);
            Assert.Equal(updated, app.Store.GeminiUpdatedAt);
            Assert.Null(app.Store.HistorySnapshot().GeminiFiveHour);
            Assert.Empty(app.Connection.Saves);
            Assert.Equal(GeminiRecoveryOutcome.Cancelled, app.Connection.Attempt?.Outcome);
        });

    [Fact]
    public void AHiddenServiceIsNotReadAndHidingItEndsTheSpinner() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.ShowCachedUsage();
        app.Store.Settings.GeminiVisible = false;
        await app.Controller.RefreshIfShownAsync();
        Assert.Empty(app.Connection.Requests);

        app.Store.Settings.GeminiVisible = true;
        var gate = new GeminiGate();
        app.Connection.Read = _ => gate.HoldAsync("SID=late");
        var refresh = app.Controller.RefreshIfShownAsync();
        await gate.Started;
        app.Store.Settings.GeminiVisible = false;
        gate.Release();
        await refresh;

        Assert.Equal(Stale("gemini_refresh_interrupted", loginRequired: false), app.Store.Gemini);
        Assert.Empty(app.Connection.Saves);
        Assert.Empty(app.Alerts.Calls);
    });

    [Fact]
    public void AFailingAlertNeitherThrowsNorSpoilsTheReading() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.Alerts.Failure = new InvalidOperationException("notifications are off");
        app.Connection.Read = _ => Task.FromResult("SID=fresh");

        await app.Controller.RefreshIfShownAsync();
        Assert.True(app.Store.Gemini.IsLoaded);

        app.Connection.FetchError = GeminiUsageError.Network;
        await app.Controller.RefreshIfShownAsync();
        Assert.Equal(ProviderStatus.Stale, app.Store.Gemini.Status);
    });

    [Fact]
    public void SummariesFollowTheAppLanguageAndAnnounceChanges() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var changes = 0;
        app.Controller.Changed += (_, _) => changes++;
        app.Connection.Read = Denied;
        await app.Controller.RefreshIfShownAsync();
        Assert.True(changes > 0);

        Assert.Equal(
            "Last automatic connection attempt: Jan 15, 5:00 PM · Browser session access permission needed",
            app.Controller.RecoveryAttemptSummary);
        Assert.StartsWith(
            "Latest refresh failure began: Jan 15, 5:00 PM\nGemini could not reconnect automatically.",
            app.Controller.RefreshFailureSummary);

        changes = 0;
        app.Store.Settings.Language = AppLanguage.Korean;
        Assert.Equal(1, changes);
        Assert.Equal(
            "최근 자동 연결 시도: 1월 15일 오후 5:00 · 브라우저 세션 접근 권한 필요",
            app.Controller.RecoveryAttemptSummary);
        Assert.StartsWith("최근 조회 실패 시작: 1월 15일 오후 5:00\n", app.Controller.RefreshFailureSummary);

        await app.Controller.RefreshIfShownAsync();
        Assert.Equal(1, changes);
    });

    [Fact]
    public void EveryErrorAndOutcomeHasItsOwnText()
    {
        var keys = Enum.GetValues<GeminiUsageError>().Select(GeminiMessages.KeyOf)
            .Concat(Enum.GetValues<GeminiRecoveryOutcome>().Select(GeminiMessages.KeyOf))
            .Append(GeminiMessages.RefreshInterruptedKey)
            .Append(GeminiMessages.RemoveFailedKey)
            .ToArray();

        Assert.All(keys, key => Assert.True(L10n.Contains(key), key));
        Assert.Equal(keys.Length, keys.Distinct().Count());
    }

    [Fact]
    public void AManualRefreshDoesNotCancelARenewalAndTheOthersDoNotWaitForIt() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        app.Store.Settings.UsageHistoryEnabled = true;
        var gate = new GeminiGate();
        app.Connection.Read = _ => gate.HoldAsync("SID=fresh");
        var others = new OtherServices();
        using var refresher = new UsageRefresher(
            app.Store,
            new UsageRefresherServices(others, others, app.Controller, others, others, app.Alerts),
            app.Connection.Time);

        var replaced = refresher.RefreshAsync();
        await gate.Started;
        var manual = refresher.RefreshAsync();
        await replaced;

        Assert.False(manual.IsCompleted);
        Assert.Equal(ProviderStatus.Reconnecting, app.Store.Gemini.Status);
        Assert.True(app.Store.Claude.IsLoaded);
        Assert.True(app.Store.Codex.IsLoaded);
        Assert.Equal(2, others.ClaudeReads);
        Assert.Empty(others.Recorded);

        gate.Release();
        await manual;
        Assert.True(app.Store.Gemini.IsLoaded);
        Assert.Single(app.Connection.Reads);
        Assert.Equal("SID=fresh", app.Connection.Session?.Cookie);
        Assert.Equal(24, Assert.Single(others.Recorded).GeminiFiveHour);
    });

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void GeminiStatusTooltipDistinguishesCachedAndMissingUsage(AppLanguage language)
    {
        using var app = new App();
        app.Store.Settings.Language = language;
        app.ShowCachedUsage();
        app.Store.Gemini = new ProviderState<GeminiUsageData>(ProviderStatus.Reconnecting, Usage);

        Assert.Contains(L10n.T("gemini_reconnecting", language), app.Store.GeminiStatusHelp);
        Assert.Contains(Assert.IsType<string>(app.Store.GeminiUpdatedText), app.Store.GeminiStatusHelp);

        app.Store.Gemini = Stale("gemini_session_expired", loginRequired: true);
        Assert.Contains(L10n.T("gemini_stale", language), app.Store.GeminiStatusHelp);

        app.Store.Gemini = ProviderState<GeminiUsageData>.Failed(new LocalizedMessage("gemini_network_error"));
        app.Store.GeminiUpdatedAt = null;
        Assert.Equal(L10n.T("load_failed", language), app.Store.GeminiStatusText);
        Assert.DoesNotContain(L10n.T("gemini_stale", language), app.Store.GeminiStatusHelp);
        Assert.Null(app.Store.GeminiUpdatedText);
    }

    [Fact]
    public void VisibilityHistoryAndMenuUseOnlyLoadedGemini()
    {
        using var app = new App();
        var settings = app.Store.Settings;
        settings.SetProviderVisible(UsageProvider.Claude, false);
        settings.SetProviderVisible(UsageProvider.Codex, false);
        Assert.Equal([UsageProvider.Gemini], settings.VisibleProviders);
        Assert.False(settings.SetProviderVisible(UsageProvider.Gemini, false));
        Assert.True(settings.GeminiVisible);

        app.Store.Gemini = ProviderState<GeminiUsageData>.Loaded(
            new GeminiUsageData(null, new GeminiUsageWindow(84, null), "TIER1"));
        Assert.Equal("84%", app.Store.MenuValue(UsageProvider.Gemini));
        Assert.True(Assert.Single(app.Store.MetricsFor(UsageProvider.Gemini)).IsWeekly);
        var source = Assert.Single(app.Store.HistorySnapshot().PressureSources);
        Assert.Equal((UsageProvider.Gemini, 84), (source.Provider, source.Utilization));
        Assert.Null(app.Store.TodayTokens().Total);

        app.Store.Gemini = ProviderState<GeminiUsageData>.Failed(new LocalizedMessage("gemini_network_error"));
        Assert.Equal("!", app.Store.MenuValue(UsageProvider.Gemini));
        Assert.Empty(app.Store.MetricsFor(UsageProvider.Gemini));
        Assert.Empty(app.Store.HistorySnapshot().PressureSources);
    }

    [Fact]
    public void ADisconnectWinsOverAConnectionThatIsStillBeingChecked() => GeminiUiThread.Run(async () =>
    {
        using var app = new App();
        var gate = new GeminiGate();
        app.Connection.Fetch = session => gate.HoldAsync(GeminiFixture.Result(session));
        var connect = app.Controller.ConnectAsync("SID=manual", 2, app.Connection.Source);
        await gate.Started;

        Assert.True(app.Controller.Disconnect());
        gate.Release();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => connect);
        Assert.Null(app.Connection.Session);
        Assert.Empty(app.Connection.Saves);
        Assert.True(app.Connection.Current.IsEmpty);
        Assert.Equal(ProviderState<GeminiUsageData>.NeedsLogin, app.Store.Gemini);
    });

    private static ProviderState<GeminiUsageData> Stale(string messageKey, bool loginRequired) =>
        new(ProviderStatus.Stale, Usage, new LocalizedMessage(messageKey), loginRequired);

    private static Task<string> Denied(CancellationToken cancellationToken) =>
        throw new BrowserSessionException(BrowserSessionError.AccessDenied);

    /// <summary>The real store, manager and controller around <see cref="GeminiFixture"/>.</summary>
    private sealed class App : IDisposable
    {
        public App()
        {
            Store = new UsageStore(
                new AppSettings { Language = AppLanguage.English, GeminiVisible = true },
                Connection.Time);
            Controller = new GeminiUsageController(Store, Connection.Manager(), Alerts, Connection.Time);
        }

        public GeminiFixture Connection { get; } = new();

        public UsageStore Store { get; }

        public RecordingAlerts Alerts { get; } = new();

        public GeminiUsageController Controller { get; }

        public DateTimeOffset ShowCachedUsage()
        {
            Store.Gemini = ProviderState<GeminiUsageData>.Loaded(Usage);
            Store.GeminiUpdatedAt = Connection.Now;
            return Connection.Now;
        }

        public void Dispose()
        {
            Controller.Dispose();
            Store.Dispose();
        }
    }

    private sealed class RecordingAlerts : IUsageAlerts
    {
        public List<string> Calls { get; } = [];

        public Exception? Failure { get; set; }

        public Task LoadedAsync(UsageProvider provider, IReadOnlyList<UsageDisplayMetric> metrics) =>
            Add($"loaded {provider} {string.Join(' ', metrics.Select(metric => metric.Id))}");

        public Task FailedAsync(UsageProvider provider, bool loginRequired) =>
            Add(loginRequired ? $"failed {provider} login" : $"failed {provider}");

        public void Forget(UsageProvider provider) => Calls.Add($"forget {provider}");

        public void ForgetHiddenProviders()
        {
        }

        private Task Add(string call)
        {
            Calls.Add(call);
            return Failure is null ? Task.CompletedTask : throw Failure;
        }
    }

    private sealed class OtherServices :
        IClaudeUsageSource,
        ICodexUsageSource,
        ILocalUsageCollector,
        IUsageHistoryRecorder
    {
        public int ClaudeReads { get; private set; }

        public List<UsageHistorySnapshot> Recorded { get; } = [];

        public bool IsAvailable => true;

        public Task<bool> HasSessionAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<ClaudeAccountSnapshot> FetchSnapshotAsync(CancellationToken cancellationToken)
        {
            ClaudeReads++;
            return Task.FromResult(UsageSamples.Claude());
        }

        public Task LogoutAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<OpenAIUsageData> FetchAsync(CancellationToken cancellationToken) =>
            Task.FromResult(UsageSamples.Codex());

        public Task<LocalUsageReading> CollectAsync(
            bool includeClaude,
            bool includeCodex,
            DateTimeOffset now,
            CancellationToken cancellationToken) => Task.FromResult(LocalUsageReading.Empty);

        public void SetEnabled(bool enabled)
        {
        }

        public Task RecordAsync(
            UsageHistorySnapshot snapshot,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            Recorded.Add(snapshot);
            return Task.CompletedTask;
        }
    }
}
