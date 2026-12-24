using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class CodexLocalCostScannerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 3, 0, 0, TimeSpan.Zero);

    private readonly TemporaryLogFolder _folder = new();
    private readonly LocalUsageFileCache<CodexLogFile> _cache = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task RequestsCountOnceAndUseTheModelOfTheirTurn()
    {
        var first = Request("one", "a");
        Write(
            "sessions/old-date/session.jsonl",
            Context("a", "gpt-6.1-sol"),
            first,
            first,
            Context("b", "gpt-6-astra"),
            Request("two", "b"),
            Request("three", "unknown"));
        Write("archived_sessions/copy.jsonl", Context("a", "gpt-6.1-sol"), first);

        var estimate = await ScanAsync();

        Assert.Equal(2, estimate.PricedRecords);
        Assert.Equal(1, estimate.UnpricedRecords);
        Assert.Equal(0.18, estimate.AvailableUsd!.Value, 9);
        Assert.False(estimate.IncompleteScan);
        Assert.Equal(Now, estimate.UpdatedAt);
    }

    [Fact]
    public async Task YesterdaysRequestsAndRunningTotalsAreNeverPriced()
    {
        Write(
            "sessions/a.jsonl",
            Context("a", "gpt-6.1-sol"),
            Request("yesterday", "a", Now.AddDays(-1)),
            RunningTotal());

        var estimate = await ScanAsync();

        Assert.Null(estimate.AvailableUsd);
        Assert.Equal(0, estimate.UnpricedRecords);
        Assert.True(estimate.IncompleteScan);
    }

    [Fact]
    public async Task RunningTotalsNextToRequestRecordsDoNotMakeTheScanIncomplete()
    {
        Write("sessions/a.jsonl", Context("a", "gpt-6.1-sol"), RunningTotal(), Request("one", "a"));

        var estimate = await ScanAsync();

        Assert.Equal(1, estimate.PricedRecords);
        Assert.False(estimate.IncompleteScan);
    }

    [Fact]
    public async Task LargeContentIsIgnoredAndInvalidUsageStaysUnpriced()
    {
        var context = JsonSerializer.Serialize(new
        {
            type = "turn_context",
            payload = new
            {
                turn_id = "a",
                model = "gpt-6.1-sol",
                instructions = string.Concat(Enumerable.Repeat("unused tool output ", 20_000)),
            },
        });
        var invalid = new[] { "true", "1.5", "null", "-1", "\"invalid\"" }.Select((value, index) =>
            Record("token_usage_record", $$$"""
                {"turn_id":"a","response_id":"invalid-{{{index}}}","usage":{"input_tokens":10000,"output_tokens":1000,"cached_input_tokens":{{{value}}}}}
                """));
        Write(
            "sessions/metadata.jsonl",
            [
                context,
                Request("valid", "a"),
                .. invalid,
                Record("response_item", """{"content":{"type":"token_usage_record","text":"not a billable record"}}"""),
            ]);

        var estimate = await ScanAsync();

        Assert.Equal(1, estimate.PricedRecords);
        Assert.Equal(5, estimate.UnpricedRecords);
        Assert.Equal(0.03, estimate.Usd, 9);
    }

    [Fact]
    public async Task TheRequestsOwnModelComesBeforeTheTurnAndALaterTurnMayForgetIt()
    {
        Write(
            "sessions/a.jsonl",
            Record("turn_context", """{"turn_id":"a","model":7,"model_name":"gpt-6.1-sol"}"""),
            Request("by-name", "a"),
            Record("token_usage_record", """
                {"turn_id":"a","response_id":"own","model":"gpt-6-astra","usage":{"input_tokens":10000,"output_tokens":1000}}
                """),
            Record("turn_context", """{"turn_id":"a"}"""),
            Request("forgotten", "a"));

        var estimate = await ScanAsync();

        Assert.Equal(0.03 + 0.15, estimate.Usd, 9);
        Assert.Equal(1, estimate.UnpricedRecords);
    }

    [Fact]
    public async Task ATurnThatBeganYesterdayStillNamesItsModel()
    {
        Write(
            "sessions/a.jsonl",
            Context("a", "gpt-6.1-sol", Now.AddDays(-1)),
            Request("one", "a"));

        Assert.Equal(0.03, (await ScanAsync()).Usd, 9);
    }

    [Fact]
    public async Task RecordsWithoutAnIdentityAreAllCountedAsUnpriced()
    {
        const string NoIdentity = """{"turn_id":"a","usage":{"input_tokens":1,"output_tokens":1}}""";
        const string EmptyIdentity = """{"turn_id":"a","response_id":"","usage":{"input_tokens":1,"output_tokens":1}}""";
        Write(
            "sessions/a.jsonl",
            Context("a", "gpt-6.1-sol"),
            Record("token_usage_record", NoIdentity),
            Record("token_usage_record", NoIdentity),
            Record("token_usage_record", EmptyIdentity));

        var estimate = await ScanAsync();

        Assert.Equal(0, estimate.PricedRecords);
        Assert.Equal(3, estimate.UnpricedRecords);
    }

    [Fact]
    public async Task CachedScansKeepArchiveCopiesAppendsDeletionsAndFutureRecordsRight()
    {
        string[] rows = [Context("a", "gpt-6.1-sol"), Request("one", "a")];
        var session = Write("sessions/a.jsonl", rows);
        Assert.Equal(1, (await ScanAsync()).PricedRecords);
        Assert.Equal(1, (await ScanAsync()).PricedRecords);

        Write("archived_sessions/a.jsonl", rows);
        Assert.Equal(1, (await ScanAsync()).PricedRecords);

        Write("sessions/a.jsonl", [.. rows, Request("two", "a")]);
        Assert.Equal(2, (await ScanAsync()).PricedRecords);

        File.Delete(session);
        Assert.Equal(1, (await ScanAsync()).PricedRecords);

        Write("archived_sessions/a.jsonl", [.. rows, Request("future", "a", Now.AddSeconds(60))]);
        Assert.Equal(1, (await ScanAsync()).PricedRecords);
        Assert.Equal(2, (await ScanAsync(Now.AddSeconds(60))).PricedRecords);
        Assert.Equal(0, (await ScanAsync(Now.AddDays(1))).PricedRecords);
    }

    [Fact]
    public async Task AHalfWrittenLineCountsOnceItIsFinished()
    {
        var path = Write("sessions/a.jsonl", Context("a", "gpt-6.1-sol"));
        var record = Encoding.UTF8.GetBytes(Request("partial", "a") + "\n");
        using var writer = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        writer.Write(record.AsSpan(0, record.Length / 2));
        writer.Flush();
        Assert.Equal(0, (await ScanAsync(Now)).PricedRecords);

        writer.Write(record.AsSpan(record.Length / 2));
        writer.Flush();

        Assert.Equal(1, (await ScanAsync(Now)).PricedRecords);
    }

    [Fact]
    public async Task OneLogFolderIsEnoughAndNoneIsUnknown()
    {
        Assert.Null(await CodexLocalCostScanner.ScanAsync(_folder.Root, Now, TimeZoneInfo.Utc));

        Write("archived_sessions/a.jsonl", Context("a", "gpt-6.1-sol"), Request("one", "a"));

        Assert.Equal(1, (await ScanAsync()).PricedRecords);
    }

    [Fact]
    public async Task ACancelledScanReportsNothing()
    {
        Write("sessions/a.jsonl", Request("one", "a"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CodexLocalCostScanner.ScanAsync(_folder.Root, Now, TimeZoneInfo.Utc, cancellation.Token));
    }

    private async Task<TokenCostEstimate> ScanAsync(DateTimeOffset? now = null)
    {
        var estimate = await CodexLocalCostScanner.ScanAsync(
            _folder.Root,
            now ?? Now,
            TimeZoneInfo.Utc,
            cache: _cache);
        Assert.NotNull(estimate);
        return estimate;
    }

    private string Write(string relativePath, params string[] rows) => _folder.Write(relativePath, rows);

    private static string Context(string turn, string model, DateTimeOffset? at = null) =>
        Record("turn_context", $$"""{"turn_id":"{{turn}}","model":"{{model}}"}""", at);

    private static string RunningTotal() => Record(
        "event_msg",
        """{"type":"token_count","info":{"total_token_usage":{"input_tokens":9000000}}}""");

    private static string Request(string id, string turn, DateTimeOffset? at = null) => Record(
        "token_usage_record",
        $$$"""
        {"turn_id":"{{{turn}}}","response_id":"{{{id}}}",
         "usage":{"input_tokens":10000,"cached_input_tokens":0,"output_tokens":1000,"reasoning_output_tokens":900},
         "thread_token_usage":{"input_tokens":9000000}}
        """,
        at);

    private static string Record(string type, string payload, DateTimeOffset? at = null) =>
        $$"""{"type":"{{type}}","timestamp":"{{(at ?? Now.AddSeconds(-60)).UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}}","payload":{{payload}}}"""
            .ReplaceLineEndings(" ");
}
