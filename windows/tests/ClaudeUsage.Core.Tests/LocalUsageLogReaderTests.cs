using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Tests;

public sealed class LocalUsageLogReaderTests : IDisposable
{
    private readonly TemporaryLogFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AnOversizeLineIsDroppedAndTheNextLinesAreStillRead()
    {
        var tooLong = Enumerable.Repeat((byte)'A', LocalUsageLogReader.MaximumLineBytes + 1);
        var path = _folder.Write("lines.jsonl", [.. tooLong, .. "\nok\nlast"u8]);

        var (lines, isComplete) = Read(path);

        Assert.False(isComplete);
        Assert.Equal(["ok", "last"], lines);
    }

    [Fact]
    public void ALineOfExactlyTheMaximumLengthIsAccepted()
    {
        var longest = Enumerable.Repeat((byte)'A', LocalUsageLogReader.MaximumLineBytes);
        var path = _folder.Write("lines.jsonl", [.. longest, .. "\nok\n"u8]);

        var (lines, isComplete) = Read(path);

        Assert.True(isComplete);
        Assert.Equal([LocalUsageLogReader.MaximumLineBytes, 2], lines.Select(line => line.Length));
    }

    [Fact]
    public void AnOversizeLastLineIsNotDelivered()
    {
        var tooLong = Enumerable.Repeat((byte)'A', LocalUsageLogReader.MaximumLineBytes + 1);
        var path = _folder.Write("lines.jsonl", [.. "ok\n"u8, .. tooLong]);

        var (lines, isComplete) = Read(path);

        Assert.False(isComplete);
        Assert.Equal(["ok"], lines);
    }

    [Theory]
    [InlineData(65_535)]
    [InlineData(65_536)]
    [InlineData(65_537)]
    [InlineData(200_000)]
    public void LinesMayCrossABlockBoundary(int length)
    {
        var first = new string('a', length);
        var path = _folder.Write("lines.jsonl", [first, "second", new string('c', length)]);

        var (lines, isComplete) = Read(path);

        Assert.True(isComplete);
        Assert.Equal([first, "second", new string('c', length)], lines);
    }

    [Fact]
    public void ByteOrderMarkCarriageReturnsAndEmptyLinesAreNotPartOfALine()
    {
        var path = _folder.Write("lines.jsonl", [0xEF, 0xBB, 0xBF, .. "one\r\n\r\n\n두 번째\r\nlast"u8]);

        var (lines, isComplete) = Read(path);

        Assert.True(isComplete);
        Assert.Equal(["one", "두 번째", "last"], lines);
    }

    [Fact]
    public void AFileThatAnotherProgramIsWritingCanBeRead()
    {
        var path = _folder.Write("lines.jsonl", ["one"]);
        using var writer = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        writer.Write("two\nthr"u8);
        writer.Flush();

        var (lines, isComplete) = Read(path);

        Assert.True(isComplete);
        Assert.Equal(["one", "two", "thr"], lines);
    }

    [Fact]
    public void AMissingOrLockedFileIsIncomplete()
    {
        var path = _folder.Write("locked.jsonl", ["one"]);
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.False(Read(path).IsComplete);
        Assert.False(Read(_folder.PathOf("missing.jsonl")).IsComplete);
    }

    [Fact]
    public void CancellationStopsTheRead()
    {
        var path = _folder.Write("lines.jsonl", ["one"]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => LocalUsageLogReader.ForEachLine(path, _ => { }, cancellation.Token));
    }

    [Fact]
    public void OnlyValidObjectsAreRecordsAndABadLineDoesNotEndTheFile()
    {
        var path = _folder.Write(
            "records.jsonl",
            [
                """{"id":"first"}""",
                """{"id":"half""",
                "not json",
                "[1,2]",
                """{"id":"\ud800"}""",
                """{"id":"last"}""",
            ]);
        var ids = new List<string?>();

        var isComplete = LocalUsageLogReader.ForEachRecord(
            path,
            isRelevant: null,
            record => ids.Add(LocalUsageLogReader.ReadString(record, "id")));

        Assert.True(isComplete);
        Assert.Equal(["first", "last"], ids);
    }

    [Theory]
    [InlineData(400, 1)]
    [InlineData(600, 0)]
    public void DeeplyNestedToolOutputIsAcceptedUpToTheMacLimit(int depth, int expectedRecords)
    {
        var nested = new string('[', depth) + new string(']', depth);
        var path = _folder.Write("records.jsonl", [$$"""{"content":{{nested}}}"""]);
        var records = 0;

        LocalUsageLogReader.ForEachRecord(path, isRelevant: null, _ => records++);

        Assert.Equal(expectedRecords, records);
    }

    [Fact]
    public void LinesThatAreNotRelevantAreNeverParsed()
    {
        var path = _folder.Write("records.jsonl", ["""{"id":"skip"}""", """{"id":"keep"}"""]);
        var ids = new List<string?>();

        LocalUsageLogReader.ForEachRecord(
            path,
            line => line.Span.IndexOf("keep"u8) >= 0,
            record => ids.Add(LocalUsageLogReader.ReadString(record, "id")));

        Assert.Equal(["keep"], ids);
    }

    [Theory]
    [InlineData("0", 0L)]
    [InlineData("12", 12L)]
    [InlineData("10.0", 10L)]
    [InlineData("1e3", 1000L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    [InlineData("9223372036854775808", null)]
    [InlineData("1e300", null)]
    [InlineData("1.5", null)]
    [InlineData("-1", null)]
    [InlineData("-1.0", null)]
    [InlineData("true", null)]
    [InlineData("false", null)]
    [InlineData("null", null)]
    [InlineData("{}", null)]
    [InlineData("[1]", null)]
    [InlineData("\"12\"", 12L)]
    [InlineData("\"+12\"", 12L)]
    [InlineData("\"-12\"", null)]
    [InlineData("\" 12 \"", null)]
    [InlineData("\"1,200\"", null)]
    [InlineData("\"12.0\"", null)]
    [InlineData("\"\"", null)]
    public void CountsAreWholeNumbersFromZeroUp(string json, long? expected)
    {
        using var document = JsonDocument.Parse(json);

        Assert.Equal(expected, LocalUsageLogReader.ReadCount(document.RootElement));
    }

    [Theory]
    [InlineData("2026-11-24T03:00:00Z", "2026-11-24T03:00:00.0000000+00:00")]
    [InlineData("2026-11-24T03:00:00.123Z", "2026-11-24T03:00:00.1230000+00:00")]
    [InlineData("2026-11-24T12:00:00.123456789+09:00", "2026-11-24T03:00:00.1234568+00:00")]
    [InlineData("2026-11-23T22:00:00-0500", "2026-11-24T03:00:00.0000000+00:00")]
    public void TimestampsMayHaveAFractionAndAnyOffset(string text, string expected) =>
        Assert.Equal(expected, LocalUsageLogReader.ReadTimestamp(text)?.ToUniversalTime().ToString("O"));

    [Theory]
    [InlineData("2026-11-24T03:00:00")]
    [InlineData("2026-11-24 03:00:00Z")]
    [InlineData("2026-11-24")]
    [InlineData("2026-02-30T03:00:00Z")]
    [InlineData(" 2026-11-24T03:00:00Z")]
    [InlineData("yesterday")]
    [InlineData("")]
    [InlineData(null)]
    public void TextThatIsNotAPointInTimeIsRejected(string? text) =>
        Assert.Null(LocalUsageLogReader.ReadTimestamp(text));

    private static (List<string> Lines, bool IsComplete) Read(string path)
    {
        var lines = new List<string>();
        var isComplete = LocalUsageLogReader.ForEachLine(path, line => lines.Add(Encoding.UTF8.GetString(line.Span)));
        return (lines, isComplete);
    }
}
