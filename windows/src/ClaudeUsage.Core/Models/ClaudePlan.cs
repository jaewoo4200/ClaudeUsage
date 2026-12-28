namespace ClaudeUsage.Core.Models;

public enum ClaudePlan
{
    Free,
    Pro,
    Max5X,

    /// <summary>claude.ai still calls it <c>max_20x</c> for some accounts.</summary>
    Ultra,

    Team,
    Enterprise,
    Unknown,
}

public static class ClaudePlanExtensions
{
    // The first match wins. "max" also stands for max_5x, so Ultra has to be checked before it.
    private static readonly (string Text, ClaudePlan Plan)[] TierTexts =
    [
        ("ultra", ClaudePlan.Ultra),
        ("max_20x", ClaudePlan.Ultra),
        ("max", ClaudePlan.Max5X),
        ("pro", ClaudePlan.Pro),
        ("team", ClaudePlan.Team),
        ("enterprise", ClaudePlan.Enterprise),
    ];

    private static readonly (string Name, ClaudePlan Plan)[] CapabilityNames =
    [
        ("claude_ultra", ClaudePlan.Ultra),
        ("claude_max", ClaudePlan.Max5X),
        ("claude_pro", ClaudePlan.Pro),
        ("claude_team", ClaudePlan.Team),
        ("claude_enterprise", ClaudePlan.Enterprise),
        ("chat", ClaudePlan.Free),
    ];

    /// <summary>Plan names are product names and stay the same in every language.</summary>
    public static string DisplayName(this ClaudePlan plan) => plan switch
    {
        ClaudePlan.Free => "Free",
        ClaudePlan.Pro => "Pro",
        ClaudePlan.Max5X => "Max 5×",
        ClaudePlan.Ultra => "Ultra",
        ClaudePlan.Team => "Team",
        ClaudePlan.Enterprise => "Enterprise",
        _ => "—",
    };

    public static string CompactName(this ClaudePlan plan) => plan switch
    {
        ClaudePlan.Enterprise => "ENT",
        _ => plan.DisplayName().ToUpperInvariant(),
    };

    /// <summary>The rate limit tier is the most specific source, so it goes before the capabilities.</summary>
    public static ClaudePlan Parse(IEnumerable<string>? capabilities, string? rateLimitTier)
    {
        foreach (var (text, plan) in TierTexts)
        {
            if (rateLimitTier?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)
            {
                return plan;
            }
        }

        var names = new HashSet<string>(capabilities ?? [], StringComparer.OrdinalIgnoreCase);
        foreach (var (name, plan) in CapabilityNames)
        {
            if (names.Contains(name))
            {
                return plan;
            }
        }

        return ClaudePlan.Unknown;
    }
}
