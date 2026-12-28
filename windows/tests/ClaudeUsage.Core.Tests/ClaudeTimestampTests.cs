using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudeTimestampTests
{
    private static readonly DateTimeOffset Reset = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("2026-12-19T10:00:00Z")]
    [InlineData("2026-12-19T10:00:00+00:00")]
    [InlineData("2026-12-19T10:00:00.000Z")]
    [InlineData("2026-12-19T10:00:00.000000+00:00")]
    [InlineData("2026-12-19T19:00:00+09:00")]
    [InlineData("2026-12-19T19:00:00+0900")]
    [InlineData("2026-12-19T04:30:00-05:30")]
    [InlineData(" 2026-12-19T10:00:00Z\n")]
    public void Parse_ReadsTheSameInstant(string raw) => Assert.Equal(Reset, ClaudeTimestamp.Parse(raw));

    [Theory]
    [InlineData("2026-12-19T10:00:00.125Z", 1_250_000)]
    [InlineData("2026-12-19T10:00:00.5+00:00", 5_000_000)]
    [InlineData("2026-12-19T10:00:00.123456789Z", 1_234_567)]
    public void Parse_KeepsFractionalSeconds(string raw, long ticks) =>
        Assert.Equal(Reset.AddTicks(ticks), ClaudeTimestamp.Parse(raw));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("invalid")]
    [InlineData("2026-12-19")]
    [InlineData("10:00")]
    [InlineData("12/19/2026")]
    [InlineData("2026-12-19T10:00:00")]
    [InlineData("2026-12-19T10:00Z")]
    [InlineData("2026-12-19 10:00:00Z")]
    [InlineData("2026-13-19T10:00:00Z")]
    [InlineData("2026-12-19T25:00:00Z")]
    [InlineData("2026-12-19T10:00:00.Z")]
    [InlineData("2026-12-19T10:00:00+99:00")]
    [InlineData("1766138400")]
    public void Parse_NeverInventsATime(string? raw) => Assert.Null(ClaudeTimestamp.Parse(raw));
}
