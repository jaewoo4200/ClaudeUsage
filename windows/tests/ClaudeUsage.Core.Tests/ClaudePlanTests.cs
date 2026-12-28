using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class ClaudePlanTests
{
    [Theory]
    [InlineData("ultra")]
    [InlineData("default_claude_ultra")]
    [InlineData("ULTRA")]
    [InlineData("max_20x")]
    [InlineData("default_claude_max_20x")]
    public void UltraIsRecognizedByItsNewAndOldTierName(string tier)
    {
        var organization = new ClaudeOrganization("fixture", null, ["claude_max"], tier);

        Assert.Equal("Ultra", organization.PlanDisplayName);
        Assert.Equal("ULTRA", organization.Plan.CompactName());
    }

    [Theory]
    [InlineData("max_5x", ClaudePlan.Max5X)]
    [InlineData("default_claude_max", ClaudePlan.Max5X)]
    [InlineData("pro", ClaudePlan.Pro)]
    [InlineData("team", ClaudePlan.Team)]
    [InlineData("enterprise", ClaudePlan.Enterprise)]
    public void TheTierGoesBeforeTheCapabilities(string tier, ClaudePlan expected) =>
        Assert.Equal(expected, ClaudePlanExtensions.Parse(["claude_ultra"], tier));

    [Theory]
    [InlineData(ClaudePlan.Ultra, "chat", "CLAUDE_ULTRA")]
    [InlineData(ClaudePlan.Max5X, "chat", "claude_pro", "claude_max")]
    [InlineData(ClaudePlan.Pro, "chat", "claude_pro")]
    [InlineData(ClaudePlan.Team, "claude_team", "claude_enterprise")]
    [InlineData(ClaudePlan.Enterprise, "claude_enterprise")]
    [InlineData(ClaudePlan.Free, "chat")]
    [InlineData(ClaudePlan.Unknown, "api")]
    [InlineData(ClaudePlan.Unknown)]
    public void WithoutAKnownTierTheHighestCapabilityDecides(ClaudePlan expected, params string[] capabilities)
    {
        Assert.Equal(expected, ClaudePlanExtensions.Parse(capabilities, null));
        Assert.Equal(expected, ClaudePlanExtensions.Parse(capabilities, "a_new_tier"));
    }

    [Theory]
    [InlineData(ClaudePlan.Free, "Free", "FREE")]
    [InlineData(ClaudePlan.Pro, "Pro", "PRO")]
    [InlineData(ClaudePlan.Max5X, "Max 5\u00D7", "MAX 5\u00D7")]
    [InlineData(ClaudePlan.Ultra, "Ultra", "ULTRA")]
    [InlineData(ClaudePlan.Team, "Team", "TEAM")]
    [InlineData(ClaudePlan.Enterprise, "Enterprise", "ENT")]
    [InlineData(ClaudePlan.Unknown, "\u2014", "\u2014")]
    public void EveryPlanHasTheMacNames(ClaudePlan plan, string displayName, string compactName)
    {
        Assert.Equal(displayName, plan.DisplayName());
        Assert.Equal(compactName, plan.CompactName());
    }
}
