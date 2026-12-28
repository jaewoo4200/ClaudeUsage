using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageHistoryRecorderTests : IDisposable
{
    private static readonly UsageHistorySnapshot Snapshot = new(claudeWeekly: 20, geminiWeekly: 30);

    private readonly HistoryDashboardFixture _fixture = new();
    private readonly UsageHistoryRecorder _recorder;

    public UsageHistoryRecorderTests()
    {
        _recorder = new UsageHistoryRecorder(_fixture.Store);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task NothingIsStoredUntilHistoryIsTurnedOn()
    {
        await _recorder.RecordAsync(Snapshot, _fixture.Now);
        Assert.False(_fixture.Store.HasSamples);

        _recorder.SetEnabled(true);
        await _recorder.RecordAsync(Snapshot, _fixture.Now);

        var sample = Assert.Single(_fixture.Store.Samples);
        Assert.Equal(_fixture.Now, sample.Timestamp);
        Assert.Equal(30, sample.GeminiWeekly);
    }

    [Fact]
    public async Task TurningHistoryOffKeepsSamplesAndStopsAddingThem()
    {
        _recorder.SetEnabled(true);
        await _recorder.RecordAsync(Snapshot, _fixture.Now);

        _recorder.SetEnabled(false);
        await _recorder.RecordAsync(Snapshot, _fixture.Now.AddHours(1));

        Assert.Single(_fixture.Store.Samples);
    }

    [Fact]
    public async Task SamplesAreAtLeastFiveMinutesApartUnlessALimitReset()
    {
        _recorder.SetEnabled(true);
        await _recorder.RecordAsync(Snapshot, _fixture.Now);
        await _recorder.RecordAsync(Snapshot, _fixture.Now.AddMinutes(4));
        Assert.Single(_fixture.Store.Samples);

        await _recorder.RecordAsync(new UsageHistorySnapshot(claudeWeekly: 2, geminiWeekly: 1), _fixture.Now.AddMinutes(4));

        Assert.Equal(2, _fixture.Store.Samples.Count);
    }

    [Fact]
    public async Task CancelledRefreshStoresNothing()
    {
        _recorder.SetEnabled(true);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _recorder.RecordAsync(Snapshot, _fixture.Now, cancellation.Token));

        Assert.False(_fixture.Store.HasSamples);
    }

    [Fact]
    public void ShownTrendFollowsVisibilityAndTheHistorySetting()
    {
        _fixture.Record(60, new UsageHistorySnapshot(claudeWeekly: 10, geminiWeekly: 40));
        _fixture.Record(0, new UsageHistorySnapshot(claudeWeekly: 12, geminiWeekly: 60));
        Assert.Equal([40d, 60d], _fixture.Store.TrendFor(_fixture.Settings, _fixture.Now).Points);

        _fixture.Settings.SetProviderVisible(UsageProvider.Gemini, visible: false);
        Assert.Equal([10d, 12d], _fixture.Store.TrendFor(_fixture.Settings, _fixture.Now).Points);

        _fixture.Settings.UsageHistoryEnabled = false;
        Assert.Empty(_fixture.Store.TrendFor(_fixture.Settings, _fixture.Now).Points);
        Assert.Equal(2, _fixture.Store.Samples.Count);
    }
}
