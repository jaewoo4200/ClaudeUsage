using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Core.Tests;

public sealed class CodexLimitSelectionTests
{
    [Fact]
    public void IndexedCodexLimitOverridesLegacySummaryWithoutDuplicateCounter()
    {
        var usage = CodexUsageMapper.Parse(
            """
            {
              "rateLimits": {"limitId": "old", "primary": {"usedPercent": 99, "windowDurationMins": 300}},
              "rateLimitsByLimitId": {
                "codex": {
                  "limitId": "codex",
                  "limitName": "Codex",
                  "primary": {"usedPercent": 24, "windowDurationMins": 300}
                }
              }
            }
            """,
            "broken optional JSON");

        Assert.Equal(24, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Empty(usage.AdditionalRateLimits);
        Assert.Null(usage.TokenActivity);
        Assert.Single(usage.Counters);
    }

    [Fact]
    public void ALimitNamedCodexUnderAnotherKeyBeatsTheLegacySummary()
    {
        var usage = CodexUsageMapper.Parse(
            """
            {
              "rateLimits": {"limitId": "old", "primary": {"usedPercent": 99}},
              "rateLimitsByLimitId": {
                "primary_pool": {"limitId": "codex", "primary": {"usedPercent": 24}},
                "gpt_5_6_sol": {"limitName": "GPT-5.6-Sol", "primary": {"usedPercent": 5}}
              }
            }
            """);

        Assert.Equal(24, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal("GPT-5.6-Sol", Assert.Single(usage.AdditionalRateLimits).LimitName);
    }

    [Fact]
    public void TheLimitIdIsComparedExactly()
    {
        var usage = CodexUsageMapper.Parse(
            """
            {
              "rateLimits": {"limitId": "legacy", "primary": {"usedPercent": 10}},
              "rateLimitsByLimitId": {
                "other": {"limitId": "Codex", "limitName": "Other", "primary": {"usedPercent": 90}}
              }
            }
            """);

        Assert.Equal(10, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Single(usage.AdditionalRateLimits);
    }

    [Fact]
    public void ACodexLimitWithoutWindowsIsAnErrorEvenWithAValidLegacySummary()
    {
        const string json = """
            {
              "rateLimits": {"limitId": "codex", "primary": {"usedPercent": 10}},
              "rateLimitsByLimitId": {"codex": {"limitId": "codex"}}
            }
            """;

        Assert.Throws<JsonException>(() => CodexUsageMapper.Parse(json));
    }

    [Fact]
    public void AnUnnamedLimitIsUsedOnlyWithoutALegacySummary()
    {
        const string indexed = """
            "rateLimitsByLimitId": {
              "aaa": {"limitName": "Named", "primary": {"usedPercent": 1}},
              "bbb": {"primary": {"usedPercent": 2}}
            }
            """;

        var fallback = CodexUsageMapper.Parse("{" + indexed + "}");
        var direct = CodexUsageMapper.Parse(
            """{"rateLimits": {"primary": {"usedPercent": 3}}, """ + indexed + "}");

        Assert.Equal(2, fallback.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal("aaa", Assert.Single(fallback.AdditionalRateLimits).MeteredFeature);
        Assert.Equal(3, direct.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal(2, direct.AdditionalRateLimits.Count);
    }

    [Fact]
    public void AnEntryWithTheIdOfTheLegacySummaryIsNotShownTwice()
    {
        var usage = CodexUsageMapper.Parse(
            """
            {
              "rateLimits": {"limitId": "workspace", "primary": {"usedPercent": 10}},
              "rateLimitsByLimitId": {
                "workspace": {"limitName": "Workspace", "primary": {"usedPercent": 10}}
              }
            }
            """);

        Assert.Empty(usage.AdditionalRateLimits);
        Assert.Single(usage.Counters);
    }

    [Fact]
    public void TheLastCodeReviewLimitWinsAndTheLimitIdAloneDoesNotMakeOne()
    {
        var usage = CodexUsageMapper.Parse(
            """
            {
              "rateLimits": {"limitId": "codex", "primary": {"usedPercent": 10}},
              "rateLimitsByLimitId": {
                "a_code_review": {"primary": {"usedPercent": 40}},
                "b_review": {"limitName": "Code Review Burst", "primary": {"usedPercent": 30}},
                "c_model": {"limitId": "code_review", "limitName": "Model C", "primary": {"usedPercent": 5}}
              }
            }
            """);

        Assert.Equal(30, usage.CodeReviewRateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal("Model C", Assert.Single(usage.AdditionalRateLimits).LimitName);
    }

    [Theory]
    [InlineData(""", "credits": null""")]
    [InlineData("")]
    public void ResetPassDetailsCanBeNullOrMissingWithoutLosingUsage(string details)
    {
        var usage = CodexUsageMapper.Parse(
            $$"""
            {
              "rateLimits": {
                "limitId": "codex",
                "planType": "pro",
                "primary": {"usedPercent": 17, "windowDurationMins": 10080, "resetsAt": 1800000000}
              },
              "rateLimitResetCredits": {
                "availableCount": 2{{details}}
              }
            }
            """);

        Assert.Equal(17, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal(OpenAIWindowKind.Weekly, usage.Counters[0].Kind);
        Assert.Equal(2, usage.RateLimitResetCredits?.UsableCount(DateTimeOffset.UnixEpoch));
        Assert.Null(usage.RateLimitResetCredits?.EarliestExpiry(DateTimeOffset.UnixEpoch));
    }

    [Theory]
    [InlineData("""{"rateLimits":{"primary":{"usedPercent":1}}}""")]
    [InlineData("""{"rateLimits":{"primary":{"usedPercent":1}},"rateLimitResetCredits":null}""")]
    public void MissingResetPassesStayNullSoTheirRowCanBeHidden(string json) =>
        Assert.Null(CodexUsageMapper.Parse(json).RateLimitResetCredits);

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"dailyUsageBuckets":null}""")]
    public void AnEmptyTokenAnswerIsKnownButHasNoValueForToday(string tokens)
    {
        var usage = CodexUsageMapper.Parse(
            """{"rateLimits":{"limitId":"codex","primary":{"usedPercent":12,"windowDurationMins":300}}}""",
            tokens);

        Assert.NotNull(usage.TokenActivity);
        Assert.Empty(usage.TokenActivity.DailyBuckets);
        Assert.Null(usage.TokenActivity.TokensOn(new DateOnly(2026, 9, 17)));
    }
}
