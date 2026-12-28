using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudeFableUsageTests
{
    private static readonly DateTimeOffset WeeklyReset = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OtherReset = new(2026, 7, 22, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ADirectWindowBorrowsTheWeeklyReset()
    {
        var fable = FableWithWeeklyReset("""{"utilization": 50}""");

        Assert.Equal(new ClaudeUsageWindow(50, WeeklyReset), fable);
    }

    [Fact]
    public void TheWeeklyResetReplacesADifferentOneOfItsOwn()
    {
        var fable = FableWithWeeklyReset("""{"utilization": 40, "resets_at": "2026-07-22T00:00:00Z"}""");

        Assert.Equal(new ClaudeUsageWindow(40, WeeklyReset), fable);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("0.5", 0.5)]
    [InlineData("0", 0)]
    public void ASmallDirectReadingIsNotScaledByTheSearch(string utilization, double expected)
    {
        var withoutReset = FableWithWeeklyReset($$"""{"utilization": {{utilization}}}""");
        var withReset = FableWithWeeklyReset(
            $$"""{"utilization": {{utilization}}, "resets_at": "2026-07-20T00:00:00Z"}""");

        Assert.Equal(new ClaudeUsageWindow(expected, WeeklyReset), withoutReset);
        Assert.Equal(new ClaudeUsageWindow(expected, WeeklyReset), withReset);
    }

    [Fact]
    public void ADirectWindowSentAsTextIsReadByTheSearch()
    {
        var fable = FableWithWeeklyReset("""{"utilization": "0.44", "resets_at": "2026-07-19T00:00:00Z"}""");

        Assert.Equal(new ClaudeUsageWindow(44, WeeklyReset), fable);
    }

    [Fact]
    public void ANegativeReadingIsNoReading()
    {
        Assert.Null(FableWithWeeklyReset("""{"utilization": -5}"""));
        Assert.Null(FableFromLimit("""{"name": "Fable", "percent": -5}"""));
    }

    [Theory]
    [InlineData("""{"scope": {"model": {"display_name": "Fable"}}, "utilization": 26}""")]
    [InlineData("""{"model": "Claude Fable", "percent_used": 26}""")]
    [InlineData("""{"id": "fable-weekly", "used_percentage": 0.26}""")]
    [InlineData("""{"modelName": "FABLE", "percent": "26"}""")]
    [InlineData("""{"models": [{"slug": "fable"}], "utilization": 26}""")]
    [InlineData("""{"fable": {"utilization": 26}}""")]
    public void ALimitIsRecognizedByAnyNameThatMentionsFable(string limit) =>
        Assert.Equal(new ClaudeUsageWindow(26, WeeklyReset), FableFromLimit(limit));

    [Theory]
    [InlineData("""{"description": "Not for Fable", "utilization": 26}""")]
    [InlineData("""{"name": "Other Model", "utilization": 26}""")]
    [InlineData("""{"a": {"b": {"c": {"d": {"e": {"name": "Fable"}}}}}, "utilization": 26}""")]
    public void OtherLimitsAreNotFable(string limit) => Assert.Null(FableFromLimit(limit));

    [Theory]
    [InlineData("used_percent", "\"0.37\"")]
    [InlineData("percentage", "\"37\"")]
    [InlineData("percent", "\"0.37\"")]
    [InlineData("usage_percent", "37")]
    [InlineData("usage_percentage", "0.37")]
    public void ANestedWeeklyWindowMayUseAnyPercentageKey(string key, string value)
    {
        var fable = FableFromLimit(
            $$$"""
            {
              "scope": {"model": {"display_name": "Fable"}},
              "weekly": {"{{{key}}}": {{{value}}}}
            }
            """);

        Assert.Equal(new ClaudeUsageWindow(37, WeeklyReset), fable);
    }

    [Theory]
    [InlineData("""{"name": "Fable", "usage": {"used": 30, "limit": 120}}""", 25d)]
    [InlineData("""{"name": "Fable", "used_tokens": "30", "token_limit": "120"}""", 25d)]
    [InlineData("""{"name": "Fable", "used": 30, "limit": 0}""", null)]
    public void AShareOfALimitCountsAsAPercentage(string limit, double? expected) =>
        Assert.Equal(expected, FableFromLimit(limit)?.Utilization);

    [Fact]
    public void ARealWeeklyRatioBeatsAZeroPlaceholder()
    {
        var fable = FableFromLimit(
            """
            {
              "name": "Fable",
              "usage": {"utilization": 0},
              "weekly": {"used": "25", "limit": "100", "resets_at": "2026-07-20T00:00:00Z"}
            }
            """);

        Assert.Equal(25, fable?.Utilization);
    }

    [Fact]
    public void ADirectZeroThatResetsWithTheWeekBeatsALimitWithoutAReset()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "seven_day": {"utilization": 35, "resets_at": "2026-07-20T00:00:00Z"},
              "seven_day_fable": {"utilization": 0, "resets_at": "2026-07-20T00:00:00Z"},
              "limits": [{"scope": {"model": {"display_name": "Fable"}}, "utilization": 26}]
            }
            """);

        Assert.Equal(new ClaudeUsageWindow(0, WeeklyReset), usage.SevenDayFable);
    }

    [Fact]
    public void WithoutAWeeklyResetALimitKeepsItsOwn()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "seven_day": {"utilization": 31, "resets_at": null},
              "limits": [{"model": "Fable", "usage_percent": 50, "reset_at": "2026-07-22T00:00:00Z"}]
            }
            """);

        Assert.Null(usage.SevenDay?.ResetsAt);
        Assert.Equal(new ClaudeUsageWindow(50, OtherReset), usage.SevenDayFable);
    }

    [Fact]
    public void TheResetOfAnUnreadableWeeklyWindowIsNotUsed()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "seven_day": {"utilization": "bad-number", "resets_at": "2026-07-20T00:00:00Z"},
              "seven_day_fable": {"utilization": 33, "resets_at": "2026-07-22T00:00:00Z"}
            }
            """);

        Assert.Null(usage.SevenDay);
        Assert.Equal(new ClaudeUsageWindow(33, OtherReset), usage.SevenDayFable);
    }

    [Fact]
    public void AWeeklyWindowBeatsAWindowThatOnlyLooksLikeOne()
    {
        var fable = FableFromLimit(
            """
            {
              "name": "Fable",
              "quota": {"type": "five_hour", "percentage": 87},
              "weekly": {"percentage": 31}
            }
            """);

        Assert.Equal(31, fable?.Utilization);
    }

    [Fact]
    public void TheFiveHourReadingNeverReplacesAMissingWeeklyOne() => Assert.Null(FableFromLimit(
        """{"scope": {"model": {"display_name": "Fable"}}, "five_hour": {"utilization": 94}}"""));

    [Fact]
    public void AnEntryThatMixesPeriodsIsNotSearchedFurther()
    {
        var fromFixture = ClaudeUsageParser.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "claude-nested-fable.json")));
        var withZeroPlaceholder = FableFromLimit(
            """
            {
              "name": "Fable",
              "usage": {"utilization": 0},
              "weekly": {"used": "25", "limit": "100", "resets_at": "2026-07-20T00:00:00Z"},
              "five_hour": {"utilization": 91}
            }
            """);

        Assert.Null(fromFixture.SevenDayFable);
        Assert.Null(withZeroPlaceholder);
    }

    [Fact]
    public void OneFableEntryDoesNotClaimItsNeighbours()
    {
        var usage = ClaudeUsageParser.Parse(
            """
            {
              "five_hour": {"utilization": 12},
              "seven_day": {"utilization": 23},
              "limits": {
                "entries": [
                  {"scope": {"model": {"display_name": "Fable"}}, "weekly": {"utilization": 21}},
                  {"scope": {"model": {"display_name": "Other Model"}}, "weekly": {"utilization": 88}}
                ]
              }
            }
            """);

        Assert.Equal(21, usage.SevenDayFable?.Utilization);
    }

    [Fact]
    public void AFableLimitIsShownWithoutTheBaseWindows()
    {
        var usage = ClaudeUsageParser.Parse(
            """{"limits": [{"name": "Fable", "weekly": {"utilization": 44}}]}""");

        Assert.Equal(new ClaudeUsageWindow(44, null), usage.SevenDayFable);
    }

    [Theory]
    [InlineData("""{"seven_day": {"utilization": 35}, "seven_day_breakdown": {"rows": [{"key": "fable", "display_name": "Fable", "percent": 90}]}}""")]
    [InlineData("""{"seven_day_breakdown": {"rows": [{"key": "fable", "display_name": "Fable", "percent": 90}]}}""")]
    [InlineData("""{"seven_day_breakdown": {"fable": {"percent": 90}}}""")]
    public void AServiceCalledFableInTheBreakdownIsNotALimit(string json)
    {
        var usage = ClaudeUsageParser.Parse(json);

        Assert.Null(usage.SevenDayFable);
        Assert.Empty(usage.AdditionalSevenDayWindows);
    }

    private static ClaudeUsageWindow? FableWithWeeklyReset(string directWindow) => ClaudeUsageParser.Parse(
        $$"""
        {
          "seven_day": {"utilization": 91, "resets_at": "2026-07-20T00:00:00Z"},
          "seven_day_fable": {{directWindow}}
        }
        """).SevenDayFable;

    private static ClaudeUsageWindow? FableFromLimit(string limit) => ClaudeUsageParser.Parse(
        $$"""
        {
          "five_hour": {"utilization": 10},
          "seven_day": {"utilization": 20, "resets_at": "2026-07-20T00:00:00Z"},
          "limits": [{{limit}}]
        }
        """).SevenDayFable;
}
