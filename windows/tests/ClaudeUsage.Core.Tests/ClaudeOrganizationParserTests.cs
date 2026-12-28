using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudeOrganizationParserTests
{
    private const string SeveralOrganizations =
        """
        [
          {"uuid": "api-only", "capabilities": ["api"]},
          {"uuid": "personal", "capabilities": ["chat"]},
          {"uuid": "team", "capabilities": ["chat"]}
        ]
        """;

    [Theory]
    [InlineData("lastActiveOrg=team; other=ignored", "team")]
    [InlineData("sessionKey=fixture;lastActiveOrg=team", "team")]
    [InlineData("sessionKey=fixture; lastActiveOrg=api-only", "api-only")]
    [InlineData("lastActiveOrg=deleted", "personal")]
    [InlineData("lastactiveorg=team", "personal")]
    [InlineData("notlastActiveOrg=team", "personal")]
    [InlineData("lastActiveOrg=", "personal")]
    [InlineData("sessionKey=fixture", "personal")]
    [InlineData("", "personal")]
    [InlineData(null, "personal")]
    public void Select_PrefersTheActiveOrganizationThenOneThatCanChat(string? cookieHeader, string expected) =>
        Assert.Equal(expected, ClaudeOrganizationParser.Select(SeveralOrganizations, cookieHeader).Id);

    [Fact]
    public void Select_FallsBackToTheFirstOrganization()
    {
        var organization = ClaudeOrganizationParser.Select(
            """[{"uuid": "first", "capabilities": ["api"]}, {"uuid": "second"}]""",
            cookieHeader: null);

        Assert.Equal("first", organization.Id);
    }

    [Fact]
    public void Select_ReadsTheNameAndThePlan()
    {
        var organization = ClaudeOrganizationParser.Select(
            ReadFixture("claude-organizations.json"),
            cookieHeader: null);

        Assert.Equal("redacted-org-001", organization.Id);
        Assert.Equal("Redacted Team", organization.Name);
        Assert.Equal(ClaudePlan.Ultra, organization.Plan);
        Assert.Equal("Ultra", organization.PlanDisplayName);
    }

    [Fact]
    public void Select_AcceptsSingleOrganizationAndCapabilityFallback()
    {
        var organization = ClaudeOrganizationParser.Select(
            """
            {
              "uuid": "redacted-single",
              "capabilities": ["claude_pro", 42, null]
            }
            """,
            cookieHeader: null);

        Assert.Equal(ClaudePlan.Pro, organization.Plan);
        Assert.Equal(["claude_pro"], organization.Capabilities);
    }

    [Fact]
    public void Select_SkipsMalformedArrayEntriesWithoutUsingTheirIdentifiers()
    {
        var organization = ClaudeOrganizationParser.Select(
            """
            [
              null,
              {"uuid": ""},
              {"uuid": 5, "capabilities": ["chat"]},
              {"uuid": "redacted-valid", "capabilities": ["chat"]}
            ]
            """,
            cookieHeader: null);

        Assert.Equal("redacted-valid", organization.Id);
        Assert.Equal(ClaudePlan.Free, organization.Plan);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("[{\"uuid\":null}]")]
    [InlineData("[{\"uuid\":\"\\ud800\"}]")]
    [InlineData("<html></html>")]
    public void Select_RejectsMissingOrganizationIdentity(string json) =>
        Assert.ThrowsAny<JsonException>(() => ClaudeOrganizationParser.Select(json, "lastActiveOrg=team"));

    private static string ReadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));
}
