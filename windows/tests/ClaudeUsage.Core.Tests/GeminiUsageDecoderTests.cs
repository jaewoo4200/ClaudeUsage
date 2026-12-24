using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using static ClaudeUsage.Core.Tests.GeminiResponses;

namespace ClaudeUsage.Core.Tests;

public sealed class GeminiUsageDecoderTests
{
    // Stands for a JSON null where a C# null would mean "use the usual value".
    private static readonly object JsonNull = JsonSerializer.SerializeToElement<object?>(null);

    [Fact]
    public void FractionsAreUsedPercentagesAndResetsStayIndependent()
    {
        var usage = GeminiUsageDecoder.Decode(Usage(
            Pool("GXU_FIVE_HOURLY", "0.01", "2026-11-24T03:22:00Z") + "," + Pool("GXU_WEEKLY", "0.02")));

        Assert.Equal(1, usage.FiveHour?.Utilization);
        Assert.Equal(2, usage.Weekly?.Utilization);
        Assert.Equal("Pro", usage.PlanDisplayName);
        Assert.Equal(new DateTimeOffset(2026, 11, 24, 3, 22, 0, TimeSpan.Zero), usage.FiveHour?.ResetsAt);
        Assert.Equal(new DateTimeOffset(2026, 11, 25, 0, 22, 0, TimeSpan.Zero), usage.Weekly?.ResetsAt);

        var changed = GeminiUsageDecoder.Decode(Usage(Pool("GXU_WEEKLY", "0.24")));
        Assert.Equal(24, changed.PrimaryUtilization);
    }

    [Fact]
    public void ZeroMissingAndUnknownWindowsAreNotConflated()
    {
        var zero = GeminiUsageDecoder.Decode(Usage(Pool("GXU_WEEKLY", "0", "invalid")));
        Assert.Null(zero.FiveHour);
        Assert.Equal(0, zero.Weekly?.Utilization);
        Assert.Null(zero.Weekly?.ResetsAt);

        foreach (var pools in new[]
                 {
                     "", Pool("GXU_WEEKLY", "null"), Pool("GXU_WEEKLY", "-0.2"), Pool("CLI_DAILY", "0.4"),
                 })
        {
            AssertFails(GeminiUsageError.NoLimits, Usage(pools));
        }

        var capped = GeminiUsageDecoder.Decode(Usage(Pool("GXU_WEEKLY", "1.2"), tier: "NEW_TIER"));
        Assert.Equal(100, capped.Weekly?.Utilization);
        Assert.Equal("Gemini app", capped.PlanDisplayName);
    }

    [Theory]
    [InlineData("{}", GeminiUsageError.ResponseChanged)]
    [InlineData("[]", GeminiUsageError.ResponseChanged)]
    [InlineData("not-json", GeminiUsageError.ResponseChanged)]
    [InlineData("""[{"data":{"viewer":{}}}]""", GeminiUsageError.ResponseChanged)]
    [InlineData("""[{"errors":[{}]}]""", GeminiUsageError.ResponseChanged)]
    [InlineData("""[{"data":{"viewer":null}}]""", GeminiUsageError.AuthExpired)]
    [InlineData("<html>Sign in</html>", GeminiUsageError.RequestRejected)]
    [InlineData("<html>Temporary challenge</html>", GeminiUsageError.RequestRejected)]
    [InlineData(")]}'\n<html>Temporary challenge</html>", GeminiUsageError.RequestRejected)]
    public void ChangedResponseAndExpiredSessionAreExplicit(string response, GeminiUsageError expected) =>
        AssertFails(expected, Encoding.UTF8.GetBytes(response));

    [Fact]
    public void GraphQLAuthenticationErrorIsNotASchemaChange()
    {
        AssertFails(GeminiUsageError.AuthExpired, WithError(hasPath: false));
        AssertFails(GeminiUsageError.AuthExpired, WithError(path: JsonNull));
        foreach (var path in new object[][]
                 {
                     [], ["viewer"], ["viewer", "rpcs"], ["viewer", "rpcs", "getUsageInfo"],
                 })
        {
            AssertFails(GeminiUsageError.AuthExpired, WithError(path: path));
        }

        AssertFails(
            GeminiUsageError.AuthExpired,
            """[{"data":null,"errors":[{"extensions":{"status":{"code":16}}}]}]"""u8);
        AssertFails(
            GeminiUsageError.AuthExpired,
            """
            [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},"errors":[
              {"path":["viewer","recommendations",0],"extensions":{"status":{"code":7}}},
              "unknown auxiliary error",
              {"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":16}}}
            ]}]
            """u8);
    }

    [Fact]
    public void DeniedUsageWithSiblingAuthenticationFailureTriggersRecovery()
    {
        AssertFails(GeminiUsageError.AuthExpired, Mixed(authPath: new[] { "viewer", "rpcs", "auxiliary" }));
        AssertFails(GeminiUsageError.AuthExpired, Mixed(authPath: new[] { "viewer", "auxiliary", "rpcs", "lookup" }));

        Assert.Equal(31, GeminiUsageDecoder.Decode(Mixed(usage: WeeklyUsage())).Weekly?.Utilization);
    }

    [Fact]
    public void MixedErrorsRequireBothScopedPermissionAndAuthenticationSignals()
    {
        foreach (var authPath in new object[]
                 {
                     new[] { "unrelated", "rpcs", "lookup" },
                     new[] { "viewer", "recommendations" },
                     new[] { "viewer", "", "rpcs", "lookup" },
                     new object[] { "viewer", "recommendations", 0 },
                     42,
                 })
        {
            AssertFails(GeminiUsageError.ResponseChanged, Mixed(authPath: authPath));
        }

        foreach (var authCode in new[] { 8, 13, 14, "16", JsonNull })
        {
            AssertFails(GeminiUsageError.ResponseChanged, Mixed(authCode: authCode));
        }

        foreach (var usageCode in new object[] { 8, 13, 14 })
        {
            AssertFails(GeminiUsageError.ResponseChanged, Mixed(usageCode: usageCode));
        }

        foreach (var usagePath in new[]
                 {
                     JsonNull, Array.Empty<string>(), new[] { "viewer", "rpcs", "other" }, 42,
                 })
        {
            AssertFails(GeminiUsageError.ResponseChanged, Mixed(usagePath: usagePath));
        }

        AssertFails(
            GeminiUsageError.ResponseChanged,
            """
            [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},
              "errors":[{"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":7}}}]},
             {"errors":[{"path":["viewer","auxiliary","rpcs","lookup"],"extensions":{"status":{"code":16}}}]}]
            """u8);
    }

    [Fact]
    public void GraphQLErrorsDoNotInvalidateAvailableUsageOrInventExpiry()
    {
        Assert.Equal(31, GeminiUsageDecoder.Decode(WithError(usage: WeeklyUsage())).Weekly?.Utilization);

        foreach (var code in new[] { 7, 8, 13, 14, 401, "16", 16.5, JsonNull })
        {
            AssertFails(GeminiUsageError.ResponseChanged, WithError(code: code));
        }

        foreach (var path in new object[]
                 {
                     new[] { "viewer", "rpcs", "getUpgradeInfo" }, new[] { "unrelated", "getUsageInfo" }, 42,
                 })
        {
            AssertFails(GeminiUsageError.ResponseChanged, WithError(path: path));
        }

        AssertFails(
            GeminiUsageError.ResponseChanged,
            """[{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},"errors":[{"message":"UNAUTHENTICATED"}]}]"""u8);
        Assert.Equal(
            0,
            GeminiUsageDecoder.Decode(
                """
                [{"data":{"viewer":{"rpcs":{"getUsageInfo":{"pools":[{"poolType":"GXU_WEEKLY","percentageUsed":0}]}}}},
                  "errors":"unexpected auxiliary field"}]
                """u8).Weekly?.Utilization);
    }

    [Theory]
    [InlineData("""{"poolType":"GXU_WEEKLY","percentageUsed":"0.3"}""")]
    [InlineData("""{"poolType":7,"percentageUsed":0.3}""")]
    [InlineData("""{"poolType":"GXU_WEEKLY","percentageUsed":0.3,"gxu":"later"}""")]
    [InlineData("""{"poolType":"GXU_WEEKLY","percentageUsed":0.3,"gxu":{"windowRefreshesAt":5}}""")]
    [InlineData("""{"poolType":"\ud800","percentageUsed":0.3}""")]
    [InlineData("null")]
    [InlineData("7")]
    public void AWrongTypeInAnyPoolIsASchemaChange(string pool) =>
        AssertFails(GeminiUsageError.ResponseChanged, Usage(Pool("GXU_FIVE_HOURLY", "0.1") + "," + pool));

    [Fact]
    public void OnlyTheFirstPoolOfAKindCounts()
    {
        AssertFails(
            GeminiUsageError.NoLimits,
            Usage(Pool("GXU_WEEKLY", "null") + "," + Pool("GXU_WEEKLY", "0.5")));
        Assert.Equal(
            10,
            GeminiUsageDecoder.Decode(
                Usage(Pool("GXU_WEEKLY", "0.1") + "," + Pool("GXU_WEEKLY", "0.5"))).PrimaryUtilization);
    }

    [Fact]
    public void AnOffsetOrLongFractionInTheResetTimeIsRead()
    {
        var usage = GeminiUsageDecoder.Decode(Usage(
            Pool("GXU_FIVE_HOURLY", "0.1", "2026-11-24T12:22:00+09:00") + ","
            + Pool("GXU_WEEKLY", "0.2", "2026-11-25T00:22:00.123456789Z")));

        Assert.Equal(new DateTimeOffset(2026, 11, 24, 3, 22, 0, TimeSpan.Zero), usage.FiveHour?.ResetsAt);
        Assert.Equal(
            new DateTime(2026, 11, 25, 0, 22, 0, DateTimeKind.Utc),
            usage.Weekly?.ResetsAt?.UtcDateTime ?? default,
            TimeSpan.FromSeconds(1));
        Assert.Null(GeminiUsageDecoder.Decode(
            Usage(Pool("GXU_WEEKLY", "0.2", "2026-11-25"))).Weekly?.ResetsAt);
    }

    [Fact]
    public void BytesThatAreNotUtf8AreASchemaChange() =>
        AssertFails(GeminiUsageError.ResponseChanged, [0x5B, 0xFF, 0xFE, 0x5D]);

    private static void AssertFails(GeminiUsageError expected, ReadOnlySpan<byte> response)
    {
        GeminiUsageError? actual = null;
        try
        {
            GeminiUsageDecoder.Decode(response);
        }
        catch (GeminiUsageException exception)
        {
            actual = exception.Error;
        }

        Assert.True(expected == actual, $"Expected {expected} but got {actual} for {Encoding.UTF8.GetString(response)}");
    }
}
