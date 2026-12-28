using System.IO;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class LocalUsageCollectorTests
{
    private static readonly DateTimeOffset Now = UsageSamples.Now;
    private static readonly TimeZoneInfo Seoul = new ManualTimeProvider(Now).LocalTimeZone;

    private readonly FakeClaudeLogs _claude = new();
    private readonly FakeCodexLogs _codex = new();
    private readonly LocalUsageCollector _collector;

    public LocalUsageCollectorTests() =>
        _collector = new LocalUsageCollector(_claude, _codex, new ManualTimeProvider(Now));

    [Fact]
    public async Task BothLogsAreReadAndThenReusedForFiveMinutes()
    {
        var first = await CollectAsync(Now);
        var second = await CollectAsync(Now.AddSeconds(299));
        Assert.Equal(1, first.Claude?.TodayTokens);
        Assert.Equal(1, first.CodexCost?.PricedRecords);
        Assert.Equal(first, second);

        var third = await CollectAsync(Now.AddSeconds(300));

        Assert.Equal(2, third.Claude?.TodayTokens);
        Assert.Equal(2, third.CodexCost?.PricedRecords);
        Assert.Equal(Now.AddSeconds(300), third.Claude?.UpdatedAt);
    }

    [Fact]
    public async Task ANewLocalDayScansAtOnce()
    {
        var beforeMidnight = new DateTimeOffset(2026, 11, 24, 23, 59, 0, TimeSpan.FromHours(9));
        await CollectAsync(beforeMidnight);

        var afterMidnight = await CollectAsync(beforeMidnight.AddMinutes(2));

        Assert.Equal(2, afterMidnight.Claude?.TodayTokens);
        Assert.Equal(2, afterMidnight.CodexCost?.PricedRecords);
    }

    [Fact]
    public async Task AClockThatWasSetBackScansAgain()
    {
        await CollectAsync(Now);

        Assert.Equal(2, (await CollectAsync(Now.AddMinutes(-1))).Claude?.TodayTokens);
    }

    [Fact]
    public async Task EachLogHasItsOwnLimitAndTurningItOffForgetsTheLastScan()
    {
        await _collector.CollectAsync(includeClaude: true, includeCodex: false, Now);
        Assert.Equal((1, 0), (_claude.Scans, _codex.Scans));

        await _collector.CollectAsync(includeClaude: true, includeCodex: true, Now.AddSeconds(60));
        Assert.Equal((1, 1), (_claude.Scans, _codex.Scans));

        var withoutClaude = await _collector.CollectAsync(false, true, Now.AddSeconds(120));
        Assert.Null(withoutClaude.Claude);
        Assert.NotNull(withoutClaude.CodexCost);

        await _collector.CollectAsync(includeClaude: true, includeCodex: true, Now.AddSeconds(180));
        Assert.Equal((2, 1), (_claude.Scans, _codex.Scans));
    }

    [Fact]
    public async Task NothingIsReadWhileHistoryIsOff()
    {
        var reading = await _collector.CollectAsync(includeClaude: false, includeCodex: false, Now);

        Assert.Equal(LocalUsageReading.Empty, reading);
        Assert.Equal((0, 0), (_claude.Scans, _codex.Scans));
    }

    [Fact]
    public async Task AMissingLogFolderIsNotLookedForEveryMinute()
    {
        _claude.HasFolder = false;

        Assert.Null((await CollectAsync(Now)).Claude);
        Assert.Null((await CollectAsync(Now.AddSeconds(60))).Claude);

        Assert.Equal(1, _claude.Scans);
    }

    [Fact]
    public async Task BothScansRunAtTheSameTimeAndACancelledOneIsRepeated()
    {
        using var cancellation = new CancellationTokenSource();
        _claude.Gate = new TaskCompletionSource();
        _codex.Gate = new TaskCompletionSource();
        var cancelled = _collector.CollectAsync(true, true, Now, cancellation.Token);
        Assert.Equal((1, 1), (_claude.Scans, _codex.Scans));

        // Both scans finish after the refresh was replaced, so their results are out of date.
        await cancellation.CancelAsync();
        _claude.Gate.SetResult();
        _codex.Gate.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        await CollectAsync(Now.AddSeconds(1));

        Assert.Equal((2, 2), (_claude.Scans, _codex.Scans));
    }

    [Fact]
    public async Task TheRealServicesCountAndPriceTheLogsOfBothTools()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ClaudeUsage-collector-{Guid.NewGuid():N}");
        try
        {
            var claudeRoot = WriteLog(
                Path.Combine(root, "claude", "projects"),
                """{"timestamp":"2026-11-24T00:59:00Z","requestId":"r","message":{"id":"m","model":"claude-opus-5-5","usage":{"input_tokens":100,"output_tokens":10}}}""",
                """{"timestamp":"2026-11-24T00:59:00Z","requestId":"r","message":{"id":"m","model":"claude-opus-5-5","usage":{"input_tokens":100,"output_tokens":20}}}""");
            _ = WriteLog(
                Path.Combine(root, "codex", "sessions"),
                """{"type":"turn_context","payload":{"turn_id":"t","model":"gpt-6.1-sol"}}""",
                """{"type":"token_usage_record","timestamp":"2026-11-24T00:59:00Z","payload":{"turn_id":"t","response_id":"a","usage":{"input_tokens":10000,"output_tokens":1000}}}""");
            var time = new ManualTimeProvider(Now);
            var collector = new LocalUsageCollector(
                new ClaudeLocalTokenUsageService(claudeRoot, time),
                new CodexLocalCostService(Path.Combine(root, "codex"), time),
                time);

            var reading = await collector.CollectAsync(includeClaude: true, includeCodex: true, Now);

            Assert.Equal(120, reading.Claude?.TodayTokens);
            Assert.Equal(0.0008, reading.Claude!.EstimatedCost!.Usd, 9);
            Assert.Equal(0.03, reading.CodexCost!.Usd, 9);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task MovingToAnotherTimeZoneMovesTheDayOfTheNextScan()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ClaudeUsage-collector-{Guid.NewGuid():N}");
        try
        {
            // 05:00 today in Seoul, but still the day before in UTC.
            var claudeRoot = WriteLog(
                Path.Combine(root, "claude", "projects"),
                """{"timestamp":"2026-11-23T20:00:00Z","requestId":"r","message":{"id":"m","model":"claude-opus-5-5","usage":{"input_tokens":100}}}""");
            _ = WriteLog(
                Path.Combine(root, "codex", "sessions"),
                """{"type":"token_usage_record","timestamp":"2026-11-23T20:00:00Z","payload":{"response_id":"a","model":"gpt-6.1-sol","usage":{"input_tokens":10000,"output_tokens":1000}}}""");
            var time = new TravellingTimeProvider(Seoul);
            var claude = new ClaudeLocalTokenUsageService(claudeRoot, time);
            var codex = new CodexLocalCostService(Path.Combine(root, "codex"), time);
            Assert.Equal(100, (await claude.FetchAsync(Now))?.TodayTokens);
            Assert.Equal(1, (await codex.FetchAsync(Now))?.PricedRecords);

            time.Zone = TimeZoneInfo.Utc;

            Assert.Equal(0, (await claude.FetchAsync(Now))?.TodayTokens);
            Assert.Equal(0, (await codex.FetchAsync(Now))?.PricedRecords);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ADayThatStartedInTheNewTimeZoneScansAtOnce()
    {
        var time = new TravellingTimeProvider(Seoul);
        var collector = new LocalUsageCollector(_claude, _codex, time);
        var beforeMidnightUtc = new DateTimeOffset(2026, 11, 24, 23, 59, 0, TimeSpan.Zero);
        await collector.CollectAsync(includeClaude: true, includeCodex: true, beforeMidnightUtc);

        time.Zone = TimeZoneInfo.Utc;
        await collector.CollectAsync(includeClaude: true, includeCodex: true, beforeMidnightUtc.AddMinutes(2));

        Assert.Equal((2, 2), (_claude.Scans, _codex.Scans));
    }

    [Fact]
    public void TheIntervalMustBePositive() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new LocalUsageCollector(_claude, _codex, scanInterval: TimeSpan.Zero));

    private static string WriteLog(string folder, params string[] lines)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "session.jsonl");
        File.WriteAllLines(path, lines);
        File.SetLastWriteTimeUtc(path, Now.UtcDateTime);
        return folder;
    }

    private Task<LocalUsageReading> CollectAsync(DateTimeOffset now) =>
        _collector.CollectAsync(includeClaude: true, includeCodex: true, now);

    private sealed class TravellingTimeProvider(TimeZoneInfo zone) : TimeProvider
    {
        public TimeZoneInfo Zone { get; set; } = zone;

        public override TimeZoneInfo LocalTimeZone => Zone;
    }

    private sealed class FakeClaudeLogs : IClaudeLocalTokenUsageService
    {
        public int Scans { get; private set; }

        public bool HasFolder { get; set; } = true;

        public TaskCompletionSource? Gate { get; set; }

        public async Task<ClaudeLocalTokenUsage?> FetchAsync(
            DateTimeOffset? now = null,
            CancellationToken cancellationToken = default)
        {
            var scan = ++Scans;
            await WaitAsync(Gate);
            return HasFolder ? new ClaudeLocalTokenUsage(scan, now!.Value) : null;
        }
    }

    private sealed class FakeCodexLogs : ICodexLocalCostService
    {
        public int Scans { get; private set; }

        public TaskCompletionSource? Gate { get; set; }

        public async Task<TokenCostEstimate?> FetchAsync(
            DateTimeOffset? now = null,
            CancellationToken cancellationToken = default)
        {
            var scan = ++Scans;
            await WaitAsync(Gate);
            return new TokenCostEstimate(now!.Value, Usd: scan, PricedRecords: scan);
        }
    }

    private static Task WaitAsync(TaskCompletionSource? gate) => gate?.Task ?? Task.CompletedTask;
}
