using System.Text.Json;
using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudeLocalTokenScanTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 3, 0, 0, TimeSpan.Zero);

    private readonly TemporaryLogFolder _folder = new();
    private readonly LocalUsageFileCache<ClaudeLogFile> _cache = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task StreamingUpdatesReplaceTheirCostInsteadOfAddingToIt()
    {
        Write("project/session.jsonl", Row(output: 10), Row(output: 20), Row(output: 10));

        var usage = await ScanAsync();

        Assert.Equal(120, usage.TodayTokens);
        Assert.Equal(1, usage.EstimatedCost?.PricedRecords);
        Assert.Equal(0.0008, usage.EstimatedCost!.Usd, 9);
        Assert.False(usage.EstimatedCost.IncompleteScan);
    }

    [Fact]
    public async Task SnapshotsAtDifferentTimesAndCopiesCountOnceAtTheirLargest()
    {
        var rows = new[] { 5, 20, 10, 20 }
            .Select((output, index) => Row(output, input: 10, cacheRead: 30, at: Now.AddSeconds(index - 60)))
            .ToArray();
        Write("session.jsonl", rows);
        Write("duplicate.jsonl", rows[1]);

        Assert.Equal(60, (await ScanAsync()).TodayTokens);
    }

    [Fact]
    public async Task CachedScansFollowNewAndTruncatedFiles()
    {
        Write("project/a.jsonl", Row(output: 10));
        Assert.Equal(110, (await ScanAsync()).TodayTokens);
        Assert.Equal(110, (await ScanAsync()).TodayTokens);

        Write("project/b.jsonl", Row(output: 10), Row(output: 20));
        var grown = await ScanAsync();
        Assert.Equal(120, grown.TodayTokens);
        Assert.Equal(1, grown.EstimatedCost?.PricedRecords);

        Write("project/b.jsonl");
        Assert.Equal(110, (await ScanAsync()).TodayTokens);
    }

    [Fact]
    public async Task MessagesWithoutAnIdAreToldApartByTime()
    {
        Write(
            "session.jsonl",
            Row(output: 10, messageId: null),
            Row(output: 10, messageId: null),
            Row(output: 20, messageId: string.Empty, at: Now.AddSeconds(-30)),
            Row(output: 30, requestId: "other"));

        // 110 once, 120 for the later one and 130 for the other request.
        Assert.Equal(360, (await ScanAsync()).TodayTokens);
    }

    [Fact]
    public async Task ARecordFromTheNearFutureCountsOnceItsTimeComes()
    {
        Write(
            "session.jsonl",
            Row(output: 10),
            Row(output: 20, messageId: "later", at: Now.AddSeconds(60)));

        Assert.Equal(110, (await ScanAsync()).TodayTokens);
        Assert.Equal(110, (await ScanAsync(Now.AddSeconds(30))).TodayTokens);
        Assert.Equal(230, (await ScanAsync(Now.AddSeconds(60))).TodayTokens);
        Assert.Equal(0, (await ScanAsync(Now.AddDays(1))).TodayTokens);
    }

    [Fact]
    public async Task UnreadableTokenFieldsAreIgnoredAndTheMessageStaysUnpriced()
    {
        Write(
            "session.jsonl",
            """{"timestamp":"2026-11-24T02:59:00Z","message":{"id":"a","model":"claude-opus-5-5","usage":{"input_tokens":1.5,"output_tokens":7,"cache_read_input_tokens":null}}}""",
            """{"timestamp":"2026-11-24T02:59:00Z","message":{"id":"b","model":"unknown-model","usage":{"input_tokens":3,"output_tokens":4}}}""");

        var usage = await ScanAsync();

        Assert.Equal(14, usage.TodayTokens);
        Assert.Null(usage.EstimatedCost?.AvailableUsd);
        Assert.Equal(2, usage.EstimatedCost?.UnpricedRecords);
    }

    [Fact]
    public async Task HugeCountsStopAtTheLargestNumber()
    {
        Write(
            "session.jsonl",
            Row(output: long.MaxValue, input: long.MaxValue),
            Row(output: 5, messageId: "other"));

        Assert.Equal(long.MaxValue, (await ScanAsync()).TodayTokens);
    }

    [Fact]
    public async Task ALockedFileMakesTheEstimateIncompleteAndIsReadLater()
    {
        Write("a.jsonl", Row(output: 10));
        var locked = Write("b.jsonl", Row(output: 20, messageId: "other"));
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var partial = await ScanAsync();
            Assert.Equal(110, partial.TodayTokens);
            Assert.True(partial.EstimatedCost?.IncompleteScan);
        }

        var complete = await ScanAsync();
        Assert.Equal(230, complete.TodayTokens);
        Assert.False(complete.EstimatedCost?.IncompleteScan);
    }

    [Fact]
    public async Task ACancelledScanReportsNothing()
    {
        Write("a.jsonl", Row(output: 10));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClaudeLocalTokenAggregator.ScanAsync(_folder.Root, Now, TimeZoneInfo.Utc, cancellation.Token));
    }

    [Fact]
    public async Task AnEmptyFolderIsZeroAndAMissingOneIsUnknown()
    {
        Assert.Equal(0, (await ScanAsync()).TodayTokens);
        Assert.Null(await ClaudeLocalTokenAggregator.ScanAsync(_folder.PathOf("missing"), Now, TimeZoneInfo.Utc));
    }

    [Fact]
    public void TheCountExpiresAtLocalMidnight()
    {
        var seoul = TimeZoneInfo.CreateCustomTimeZone("Test/Seoul", TimeSpan.FromHours(9), "Seoul", "Seoul");
        var beforeMidnight = new DateTimeOffset(2026, 9, 16, 14, 59, 0, TimeSpan.Zero);
        var usage = new ClaudeLocalTokenUsage(1_234, beforeMidnight);

        Assert.Equal(1_234, usage.TokensOn(beforeMidnight, seoul));
        Assert.Null(usage.TokensOn(beforeMidnight.AddSeconds(120), seoul));
        Assert.Null(new ClaudeLocalTokenUsage(-1, beforeMidnight).TokensOn(beforeMidnight, seoul));
    }

    private async Task<ClaudeLocalTokenUsage> ScanAsync(DateTimeOffset? now = null)
    {
        var usage = await ClaudeLocalTokenAggregator.ScanAsync(
            _folder.Root,
            now ?? Now,
            TimeZoneInfo.Utc,
            cache: _cache);
        Assert.NotNull(usage);
        Assert.Equal(now ?? Now, usage.UpdatedAt);
        return usage;
    }

    private string Write(string relativePath, params string[] rows)
    {
        var path = _folder.Write(relativePath, rows);
        File.SetLastWriteTimeUtc(path, Now.AddDays(2).UtcDateTime);
        return path;
    }

    private static string Row(
        long output,
        long input = 100,
        long? cacheRead = null,
        string requestId = "request",
        string? messageId = "message",
        DateTimeOffset? at = null)
    {
        var usage = new Dictionary<string, object> { ["input_tokens"] = input, ["output_tokens"] = output };
        if (cacheRead is { } read)
        {
            usage["cache_read_input_tokens"] = read;
        }

        return JsonSerializer.Serialize(new
        {
            timestamp = (at ?? Now.AddSeconds(-60)).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
            requestId,
            message = new { id = messageId, model = "claude-opus-5-5", usage },
        });
    }
}
