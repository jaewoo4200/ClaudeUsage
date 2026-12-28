using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudeUsageParserTests
{
    [Fact]
    public void Parse_KeepsTopLevelPercentagesAsTheyAre()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "five_hour": {"utilization": 1},
              "seven_day": {"utilization": 0.5},
              "seven_day_sonnet": {"utilization": 1},
              "seven_day_opus": {"utilization": 0},
              "seven_day_omelette": {"utilization": 0.25},
              "seven_day_new_model": {"utilization": 1},
              "extra_usage": {"utilization": 0.5}
            }
            """);

        Assert.Equal(1, usage.FiveHour?.Utilization);
        Assert.Equal(0.5, usage.SevenDay?.Utilization);
        Assert.Equal(1, usage.SevenDaySonnet?.Utilization);
        Assert.Equal(0, usage.SevenDayOpus?.Utilization);
        Assert.Equal(0.25, usage.SevenDayOmelette?.Utilization);
        Assert.Equal(1, usage.AdditionalSevenDayWindows["seven_day_new_model"].Utilization);
        Assert.Equal(0.5, usage.ExtraUsage?.Utilization);
    }

    [Fact]
    public void Parse_DoesNotLimitAReadingAboveOneHundredPercent()
    {
        var usage = ClaudeUsageParser.Parse("""{"seven_day": {"utilization": 104.5}}""");

        Assert.Equal(104.5, usage.SevenDay?.Utilization);
    }

    [Fact]
    public void Parse_ReadsExtraUsage()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {"extra_usage": {
              "is_enabled": true, "monthly_limit": 100.5, "used_credits": 20.25,
              "utilization": 50, "currency": "USD"
            }}
            """);

        Assert.Equal(new ClaudeExtraUsage(true, 100.5, 20.25, 50, "USD"), usage.ExtraUsage);
    }

    [Fact]
    public void Parse_AcceptsOnlyJsonNumbersAtTheTopLevel()
    {
        var usage = ClaudeUsageParser.Parse(ReadFixture("claude-nested-fable.json"));

        Assert.Null(usage.FiveHour);
        Assert.Equal(42, usage.SevenDay?.Utilization);
        Assert.Null(usage.SevenDaySonnet);
        Assert.Equal(11, usage.SevenDayOpus?.Utilization);
        Assert.Empty(usage.AdditionalSevenDayWindows);
        Assert.Equal(new ClaudeExtraUsage(false, 0, 0, 0, "USD"), usage.ExtraUsage);
    }

    [Fact]
    public void Parse_MalformedOptionalCountersDoNotDestroyBaseUsage()
    {
        var usage = ClaudeUsageParser.Parse(ReadFixture("claude-malformed-optionals.json"));

        Assert.Equal(22, usage.FiveHour?.Utilization);
        Assert.Null(usage.SevenDay);
        Assert.Null(usage.SevenDaySonnet);
        Assert.Null(usage.SevenDayOpus);
        Assert.Null(usage.SevenDayOmelette);
        Assert.Null(usage.SevenDayFable);
        Assert.Empty(usage.AdditionalSevenDayWindows);
        Assert.Equal(new ClaudeExtraUsage(false, 0, 0, 0, null), usage.ExtraUsage);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"bad\"")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"utilization\":null}")]
    [InlineData("{\"utilization\":true}")]
    [InlineData("{\"utilization\":\"0.19\"}")]
    [InlineData("{\"utilization\":\"unknown\"}")]
    [InlineData("{\"utilization\":-1}")]
    [InlineData("{\"utilization\":1e999}")]
    [InlineData("{\"Utilization\":5}")]
    [InlineData("{\"percentage\":5}")]
    public void Parse_AnUnreadableWindowIsMissingAndTheOtherOnesStay(string window)
    {
        var usage = ClaudeUsageParser.Parse(
            $$"""
            {
              "five_hour": {{window}},
              "seven_day_model": {{window}},
              "seven_day": {"utilization": 88}
            }
            """);

        Assert.Null(usage.FiveHour);
        Assert.Empty(usage.AdditionalSevenDayWindows);
        Assert.Equal(88, usage.SevenDay?.Utilization);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"five_hour\":null,\"seven_day\":{}}")]
    [InlineData("{\"message\":\"no limits\"}")]
    public void Parse_AcceptsAnAccountWithoutLimits(string json)
    {
        var usage = ClaudeUsageParser.Parse(json);

        Assert.Empty(usage.Counters);
        Assert.Null(usage.FiveHour);
        Assert.Null(usage.SevenDay);
        Assert.Null(usage.SevenDayBreakdown);
        Assert.Null(usage.ExtraUsage);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("5")]
    [InlineData("<html></html>")]
    [InlineData("{\"five_hour\":")]
    [InlineData("{\"limits\":[{\"name\":\"\\ud800\"}]}")]
    public void Parse_RejectsWhatIsNotAReadableObject(string json) =>
        Assert.ThrowsAny<JsonException>(() => ClaudeUsageParser.Parse(json));

    [Fact]
    public void Parse_KeepsUnknownLimitsWithARealReadingIncludingZero()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "seven_day_metadata": {"rows": []},
              "seven_day_empty": {},
              "seven_day_null": null,
              "seven_day_bad": {"utilization": "unknown"},
              "seven_day_negative": {"utilization": -1},
              "seven_day_new_model": {"utilization": 0},
              "seven_day_next_model": {"utilization": 12.5},
              "thirty_day": {"utilization": 7}
            }
            """);

        Assert.Equal(
            ["seven_day_new_model", "seven_day_next_model"],
            usage.AdditionalSevenDayWindows.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(0, usage.AdditionalSevenDayWindows["seven_day_new_model"].Utilization);
        Assert.Equal(12.5, usage.AdditionalSevenDayWindows["seven_day_next_model"].Utilization);
    }

    [Fact]
    public void Parse_AnotherFableKeyIsTheFableLimitAndALimitOfItsOwn()
    {
        var usage = ClaudeUsageParser.Parse(
            """{"seven_day": {"utilization": 50}, "fable_weekly": {"utilization": 12}}""");

        Assert.Equal(12, usage.SevenDayFable?.Utilization);
        Assert.Equal(12, usage.AdditionalSevenDayWindows["fable_weekly"].Utilization);
    }

    [Fact]
    public void Parse_ReadsTheSameInstantFromEveryResetNotation()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "five_hour": {"utilization": 23, "resets_at": "2026-12-19T10:00:00Z"},
              "seven_day": {"utilization": 91, "resets_at": "2026-12-19T19:00:00+09:00"},
              "seven_day_omelette": {"utilization": 35, "resets_at": "2026-12-19T10:00:00.125Z"},
              "seven_day_other": {"utilization": 9, "resets_at": "2026-12-19T10:00:00.000000+00:00"}
            }
            """);

        var reset = new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(reset, usage.FiveHour?.ResetsAt);
        Assert.Equal(reset, usage.SevenDay?.ResetsAt);
        Assert.Equal(reset.AddMilliseconds(125), usage.SevenDayOmelette?.ResetsAt);
        Assert.Equal(reset, usage.AdditionalSevenDayWindows["seven_day_other"].ResetsAt);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("false")]
    [InlineData("{}")]
    [InlineData("1766138400")]
    [InlineData("\"invalid\"")]
    [InlineData("\"2026-12-19\"")]
    public void Parse_AnUnknownResetKeepsTheReadingAndInventsNoTime(string reset)
    {
        var usage = ClaudeUsageParser.Parse(
            $$"""
            {
              "seven_day": {"utilization": 91, "resets_at": {{reset}}},
              "seven_day_fable": {"utilization": 50}
            }
            """);

        Assert.Equal(new ClaudeUsageWindow(91, null), usage.SevenDay);
        Assert.Equal(new ClaudeUsageWindow(50, null), usage.SevenDayFable);
    }

    [Fact]
    public void Counters_ExposeKnownAndUnknownLimitsButNotSonnetOrOpus()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "five_hour": {"utilization": 17},
              "seven_day": {"utilization": 42},
              "seven_day_sonnet": {"utilization": 8},
              "seven_day_opus": {"utilization": 11},
              "seven_day_fable": {"utilization": 43},
              "seven_day_future_model": {"utilization": 12.5}
            }
            """);

        Assert.Equal(
            ["five_hour", "seven_day", "seven_day_fable", "seven_day_future_model"],
            usage.Counters.Select(counter => counter.Id));
        Assert.Contains(usage.Counters, counter => counter.Id == "five_hour" && !counter.IsWeekly);
        Assert.Contains(usage.Counters, counter => counter.Id == "seven_day_fable" && counter.DisplayName == "Claude Fable");
        Assert.Contains(
            usage.Counters,
            counter => counter.Id == "seven_day_future_model"
                && counter.DisplayName == "Claude Future Model");
    }

    private static string ReadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));
}
