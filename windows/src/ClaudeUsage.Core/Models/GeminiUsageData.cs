namespace ClaudeUsage.Core.Models;

public sealed record GeminiUsageWindow(double Utilization, DateTimeOffset? ResetsAt);

/// <summary>Gemini Apps subscription limits, not Gemini CLI or Google Cloud API quotas.</summary>
public sealed record GeminiUsageData(
    GeminiUsageWindow? FiveHour,
    GeminiUsageWindow? Weekly,
    string? SubscriptionTier)
{
    public double? PrimaryUtilization => FiveHour?.Utilization ?? Weekly?.Utilization;

    /// <summary>Only a tier seen in a real web response is named; others are not guessed.</summary>
    public string PlanDisplayName => SubscriptionTier == "TIER1" ? "Pro" : "Gemini app";
}
