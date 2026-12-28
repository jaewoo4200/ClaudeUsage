using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudeBreakdownParserTests
{
    [Fact]
    public void TheBreakdownIsAMixAndFableKeepsItsOwnLimit()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "five_hour": {"utilization": 5, "resets_at": "2026-09-17T09:30:00.000Z"},
              "seven_day": {"utilization": 35, "resets_at": "2026-09-20T22:59:59.000Z"},
              "limits": [{"scope": {"model": {"display_name": "Fable"}}, "utilization": 26}],
              "seven_day_breakdown": {
                "as_of": "2026-09-17T05:22:10.010806+00:00",
                "window_started_at": "2026-09-13T22:59:59Z",
                "rows": [
                  {"key": "claude_code", "display_name": "Claude Code", "percent": 90},
                  {"key": "chat", "display_name": "Chats", "percent": 9},
                  {"key": "cowork", "display_name": "Cowork", "percent": 1},
                  {"key": "other", "display_name": "Other", "percent": 0}
                ]
              }
            }
            """);

        Assert.Equal(5, usage.FiveHour?.Utilization);
        Assert.Equal(35, usage.SevenDay?.Utilization);
        Assert.Equal(new ClaudeUsageWindow(26, usage.SevenDay?.ResetsAt), usage.SevenDayFable);
        Assert.Empty(usage.AdditionalSevenDayWindows);
        var breakdown = Assert.IsType<ClaudeUsageBreakdown>(usage.SevenDayBreakdown);
        Assert.Equal(
            new DateTimeOffset(2026, 9, 17, 5, 22, 10, TimeSpan.Zero).AddMicroseconds(10_806),
            breakdown.AsOf);
        Assert.Equal(new DateTimeOffset(2026, 9, 13, 22, 59, 59, TimeSpan.Zero), breakdown.WindowStartedAt);
        Assert.Equal(
            [
                new("claude_code", "Claude Code", 90),
                new("chat", "Chats", 9),
                new("cowork", "Cowork", 1),
                new("other", "Other", 0),
            ],
            breakdown.Rows);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("\"rows\"")]
    [InlineData("{\"rows\":null}")]
    [InlineData("{\"rows\":{}}")]
    public void AnUnreadableBreakdownDoesNotDiscardOtherUsage(string breakdown)
    {
        var usage = ClaudeUsageParser.Parse(
            $$"""{"seven_day": {"utilization": 35}, "seven_day_breakdown": {{breakdown}}}""");

        Assert.Equal(35, usage.SevenDay?.Utilization);
        Assert.Null(usage.SevenDayBreakdown);
        Assert.Empty(usage.AdditionalSevenDayWindows);
    }

    [Fact]
    public void UnreadableRowsAreSkippedAndUnknownServicesKept()
    {
        var breakdown = Breakdown(
            """
            {"rows": [
              {"key": "claude_code", "percent": 0},
              {"key": "claude_code", "percent": 20},
              {"key": "future_service", "display_name": " New service ", "percent": 42.5},
              {"key": "blank_name", "display_name": " ", "percent": 100},
              {"key": "missing_percent"},
              {"key": "text_percent", "percent": "3"},
              {"key": "negative", "percent": -3},
              {"key": "too_high", "percent": 101},
              {"key": "", "percent": 3},
              {"key": " ", "percent": 3},
              {"key": 7, "percent": 3},
              {"percent": 3},
              null, false, "invalid", []
            ]}
            """);

        Assert.Equal(
            [
                new("claude_code", "claude_code", 0),
                new("future_service", "New service", 42.5),
                new("blank_name", "blank_name", 100),
            ],
            breakdown?.Rows);
    }

    [Fact]
    public void AnInvalidDateIsUnknownAndTheRowsStay()
    {
        var breakdown = Breakdown(
            """{"as_of": "2026-09-17", "window_started_at": 5, "rows": [{"key": "chat", "percent": 9}]}""");

        Assert.Null(breakdown?.AsOf);
        Assert.Null(breakdown?.WindowStartedAt);
        Assert.Single(breakdown!.Rows);
    }

    private static ClaudeUsageBreakdown? Breakdown(string json) =>
        ClaudeUsageParser.Parse($$"""{"seven_day_breakdown": {{json}}}""").SevenDayBreakdown;
}
