using System.IO;
using System.Text.Json;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageRefresherTests : IDisposable
{
    private readonly ManualTimeProvider _time = new(UsageSamples.Now);
    private readonly AppSettings _settings = new() { Language = AppLanguage.English };
    private readonly FakeServices _fake = new();
    private readonly UsageStore _store;
    private readonly UsageRefresher _refresher;

    public UsageRefresherTests()
    {
        _store = new UsageStore(_settings, _time);
        _refresher = new UsageRefresher(_store, _fake.Services, _time);
    }

    public void Dispose()
    {
        _refresher.Dispose();
        _store.Dispose();
    }

    [Fact]
    public async Task RefreshStoresBothReadingsAndReportsThem()
    {
        await _refresher.RefreshAsync();

        Assert.True(_store.Claude.IsLoaded);
        Assert.True(_store.Codex.IsLoaded);
        Assert.Equal(UsageSamples.Now, _store.ClaudeUpdatedAt);
        Assert.False(_store.IsRefreshing);
        Assert.Equal(["loaded Claude", "loaded Codex"], _fake.Alerts.Order());
        Assert.Equal(0, _fake.GeminiCalls);
    }

    [Fact]
    public async Task HiddenProvidersAreNeverAsked()
    {
        _settings.UsageHistoryEnabled = true;
        _settings.GeminiVisible = true;
        _settings.ClaudeVisible = false;

        await _refresher.RefreshAsync();

        Assert.Equal(0, _fake.ClaudeCalls);
        Assert.Equal(1, _fake.CodexCalls);
        Assert.Equal(1, _fake.GeminiCalls);
        Assert.Equal((false, true), _fake.LastCollection);
    }

    [Fact]
    public async Task ASlowGeminiReadingIsStillPartOfTheOneHistorySample()
    {
        _settings.UsageHistoryEnabled = true;
        _settings.GeminiVisible = true;
        var gemini = new TaskCompletionSource();
        _fake.Gemini = () => gemini.Task;

        var refresh = _refresher.RefreshAsync();
        await WaitUntilAsync(() => _store.Claude.IsLoaded && _store.Codex.IsLoaded);
        _time.Advance(TimeSpan.FromSeconds(30));

        Assert.Empty(_fake.Recorded);
        Assert.True(_store.IsRefreshing);

        _store.Gemini = ProviderState<GeminiUsageData>.Loaded(new GeminiUsageData(
            new GeminiUsageWindow(24, UsageSamples.Now.AddHours(3)),
            null,
            null));
        gemini.SetResult();
        await refresh;

        Assert.Equal(24, Assert.Single(_fake.Recorded).GeminiFiveHour);
    }

    [Fact]
    public async Task ANewerRefreshDoesNotWaitForTheGeminiReadingOfTheOldOne()
    {
        _settings.UsageHistoryEnabled = true;
        _settings.GeminiVisible = true;
        _fake.Gemini = () => new TaskCompletionSource().Task;
        var first = _refresher.RefreshAsync();
        _fake.Gemini = () => Task.CompletedTask;

        await _refresher.RefreshAsync();
        await first;

        Assert.Single(_fake.Recorded);
        Assert.False(_store.IsRefreshing);
    }

    [Theory]
    [InlineData(ClaudeUsageErrorKind.NoCookie, ProviderStatus.NeedsLogin, null)]
    [InlineData(ClaudeUsageErrorKind.AuthenticationExpired, ProviderStatus.NeedsLogin, "failed Claude login")]
    [InlineData(ClaudeUsageErrorKind.InvalidResponse, ProviderStatus.Error, "failed Claude")]
    [InlineData(ClaudeUsageErrorKind.Network, ProviderStatus.Error, "failed Claude")]
    public async Task ClaudeFailuresMapToTheMacStates(
        ClaudeUsageErrorKind kind,
        ProviderStatus expected,
        string? alert)
    {
        _settings.CodexVisible = false;
        _fake.Alerts.Clear();
        _fake.Claude = _ => throw new ClaudeUsageException(kind, "HTTP 500");

        await _refresher.RefreshAsync();

        Assert.Equal(expected, _store.Claude.Status);
        Assert.Equal(alert is null ? [] : [alert], _fake.Alerts);
    }

    [Fact]
    public async Task AShortOutageKeepsTheLastReadings()
    {
        await _refresher.RefreshAsync();
        _fake.Claude = _ => throw new ClaudeUsageException(ClaudeUsageErrorKind.Network, "offline");
        _fake.Codex = _ => throw new CodexRpcException(CodexRpcErrorKind.Timeout, "slow");

        await _refresher.RefreshAsync();

        Assert.True(_store.Claude.IsLoaded);
        Assert.True(_store.Codex.IsLoaded);
    }

    [Fact]
    public async Task CodexFailuresMapToTheMacStates()
    {
        _settings.ClaudeVisible = false;
        await _refresher.RefreshAsync();
        _fake.Codex = _ => throw new CodexRpcException(CodexRpcErrorKind.AuthenticationRequired, "login");
        await _refresher.RefreshAsync();
        Assert.Equal("openai_session_expired", _store.Codex.Message?.Key);

        _fake.Codex = _ => throw new CodexRpcException(CodexRpcErrorKind.Unavailable, "missing");
        await _refresher.RefreshAsync();
        Assert.Equal(ProviderStatus.Unavailable, _store.Codex.Status);

        _fake.Codex = _ => throw new JsonException("shape");
        await _refresher.RefreshAsync();
        Assert.Equal("openai_decode_failed", _store.Codex.Message?.Key);
    }

    [Theory]
    [InlineData(CodexRpcErrorKind.Rejected, "server busy", "Network error: server busy")]
    [InlineData(CodexRpcErrorKind.ProcessExited, "app-server closed", "Network error: app-server closed")]
    [InlineData(CodexRpcErrorKind.Protocol, "unused", "Couldn't read Codex usage data")]
    public async Task CodexErrorsAreWordedAsOnMac(CodexRpcErrorKind kind, string message, string expected)
    {
        _fake.Codex = _ => throw new CodexRpcException(kind, message);

        await _refresher.RefreshAsync();

        Assert.Equal(expected, _store.ErrorTextOf(UsageProvider.Codex));
    }

    [Fact]
    public async Task ShowingSparkLimitsDoesNotReadCodexAgain()
    {
        _refresher.Start();
        await WaitUntilAsync(() => _fake.CodexCalls == 1 && !_store.IsRefreshing);
        var before = _store.MetricsFor(UsageProvider.Codex).Count;

        _settings.ShowCodexSpark = true;
        await Task.Delay(50);

        Assert.Equal(before + 1, _store.MetricsFor(UsageProvider.Codex).Count);
        Assert.Equal(1, _fake.CodexCalls);
    }

    [Fact]
    public async Task ANewerRefreshReplacesTheRunningOneWithoutItsResult()
    {
        var gate = new TaskCompletionSource();
        _fake.Claude = async token =>
        {
            await gate.Task.WaitAsync(token);
            return UsageSamples.Claude(fiveHour: 1);
        };
        var first = _refresher.RefreshAsync();
        _fake.Claude = _ => Task.FromResult(UsageSamples.Claude(fiveHour: 2));

        await _refresher.RefreshAsync();
        gate.SetResult();
        await first;

        Assert.Equal(2, _store.PrimaryUtilization(UsageProvider.Claude));
        Assert.False(_store.IsRefreshing);
        Assert.Single(_fake.Alerts, alert => alert == "loaded Claude");
    }

    [Fact]
    public async Task HistoryIsRecordedOnlyWhileItIsOn()
    {
        await _refresher.RefreshAsync();
        Assert.Empty(_fake.Recorded);
        Assert.Equal((false, false), _fake.LastCollection);

        _settings.UsageHistoryEnabled = true;
        await _refresher.RefreshAsync();

        Assert.Equal(37, Assert.Single(_fake.Recorded).ClaudeFiveHour);
        Assert.Equal(600, _store.ClaudeTokensToday);
        Assert.NotNull(_store.CodexLocalCost);

        _settings.UsageHistoryEnabled = false;
        Assert.Null(_store.ClaudeTokensToday);
        Assert.Null(_store.CodexLocalCost);
        Assert.False(_fake.HistoryEnabled);
    }

    [Fact]
    public async Task SigningOutForgetsClaudeEvenWhenARefreshFollows()
    {
        await _refresher.RefreshAsync();
        _fake.Claude = _ => throw new ClaudeUsageException(ClaudeUsageErrorKind.NoCookie, "none");

        await _refresher.SignOutClaudeAsync();

        Assert.Equal(ProviderStatus.NeedsLogin, _store.Claude.Status);
        Assert.Null(_store.ClaudeUpdatedAt);
        Assert.Contains("forget Claude", _fake.Alerts);
    }

    [Fact]
    public async Task AFailedSignOutIsReportedToTheCaller()
    {
        await _refresher.RefreshAsync();
        _fake.Logout = () => throw new IOException("locked");

        await Assert.ThrowsAsync<IOException>(() => _refresher.SignOutClaudeAsync());

        Assert.True(_store.Claude.IsLoaded);
    }

    [Fact]
    public async Task TheTimerWaitsAFullMinuteAfterEachRefresh()
    {
        _refresher.Start();
        await WaitUntilAsync(() => _fake.CodexCalls == 1 && !_store.IsRefreshing);
        await Task.Delay(50);

        _time.Advance(TimeSpan.FromSeconds(59));
        await Task.Delay(50);
        Assert.Equal(1, _fake.CodexCalls);

        _time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => _fake.CodexCalls == 2);
    }

    [Fact]
    public async Task EveryRefreshLooksUpTheTimeZoneAgain()
    {
        var before = TimeZoneInfo.Local;
        Assert.Same(before, TimeZoneInfo.Local);

        await _refresher.RefreshAsync();

        Assert.NotSame(before, TimeZoneInfo.Local);
    }

    [Fact]
    public async Task ASlowSearchForCodexHoldsUpNeitherTheCallerNorTheFirstRefresh()
    {
        using var found = new ManualResetEventSlim();
        _fake.FindCodex = () => !found.Wait(TimeSpan.FromSeconds(20));
        try
        {
            await Task.Run(_refresher.Start).WaitAsync(TimeSpan.FromSeconds(5));
            await WaitUntilAsync(() => _store.Claude.IsLoaded && _store.Codex.IsLoaded);
        }
        finally
        {
            found.Set();
        }

        // The search ends without a result, after a reading arrived.
        await Task.Delay(50);
        Assert.True(_store.Codex.IsLoaded);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMissingCodexIsShownWithoutAReading(bool isVisible)
    {
        _settings.CodexVisible = isVisible;
        _fake.FindCodex = static () => false;
        _fake.Codex = async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return UsageSamples.Codex();
        };

        _refresher.Start();

        await WaitUntilAsync(() => _store.Codex.Status == ProviderStatus.Unavailable);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class FakeServices :
        IClaudeUsageSource,
        ICodexUsageSource,
        IGeminiUsageRefresher,
        ILocalUsageCollector,
        IUsageHistoryRecorder,
        IUsageAlerts
    {
        private readonly object _gate = new();

        public UsageRefresherServices Services => new(this, this, this, this, this, this);

        public Func<CancellationToken, Task<ClaudeAccountSnapshot>> Claude { get; set; } =
            _ => Task.FromResult(UsageSamples.Claude());

        public Func<CancellationToken, Task<OpenAIUsageData>> Codex { get; set; } =
            _ => Task.FromResult(UsageSamples.Codex());

        public Func<Task> Gemini { get; set; } = static () => Task.CompletedTask;

        public Action Logout { get; set; } = static () => { };

        public List<string> Alerts { get; } = [];

        public List<UsageHistorySnapshot> Recorded { get; } = [];

        public int ClaudeCalls { get; private set; }

        public int CodexCalls { get; private set; }

        public int GeminiCalls { get; private set; }

        public (bool Claude, bool Codex) LastCollection { get; private set; }

        public bool HistoryEnabled { get; private set; }

        public Func<bool> FindCodex { get; set; } = static () => true;

        public bool IsAvailable => FindCodex();

        public Task<bool> HasSessionAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<ClaudeAccountSnapshot> FetchSnapshotAsync(CancellationToken cancellationToken)
        {
            ClaudeCalls++;
            return Claude(cancellationToken);
        }

        public Task LogoutAsync(CancellationToken cancellationToken)
        {
            Logout();
            return Task.CompletedTask;
        }

        public Task<OpenAIUsageData> FetchAsync(CancellationToken cancellationToken)
        {
            CodexCalls++;
            return Codex(cancellationToken);
        }

        public Task RefreshIfShownAsync()
        {
            GeminiCalls++;
            return Gemini();
        }

        public Task<LocalUsageReading> CollectAsync(
            bool includeClaude,
            bool includeCodex,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            LastCollection = (includeClaude, includeCodex);
            return Task.FromResult(new LocalUsageReading(
                includeClaude ? new ClaudeLocalTokenUsage(600, now) : null,
                includeCodex ? new TokenCostEstimate(now, 1.25, 3, 0, false) : null));
        }

        public void SetEnabled(bool enabled) => HistoryEnabled = enabled;

        public Task RecordAsync(
            UsageHistorySnapshot snapshot,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            Recorded.Add(snapshot);
            return Task.CompletedTask;
        }

        public Task LoadedAsync(UsageProvider provider, IReadOnlyList<UsageDisplayMetric> metrics) =>
            Add($"loaded {provider}");

        public Task FailedAsync(UsageProvider provider, bool loginRequired) =>
            Add(loginRequired ? $"failed {provider} login" : $"failed {provider}");

        public void Forget(UsageProvider provider) => Add($"forget {provider}");

        public void ForgetHiddenProviders() => Add("forget hidden");

        private Task Add(string alert)
        {
            lock (_gate)
            {
                Alerts.Add(alert);
            }

            return Task.CompletedTask;
        }
    }
}
