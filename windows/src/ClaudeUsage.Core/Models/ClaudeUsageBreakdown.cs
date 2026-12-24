namespace ClaudeUsage.Core.Models;

/// <summary>One service's share of the consumed Claude weekly usage. It is not a limit.</summary>
public sealed record ClaudeUsageBreakdownRow(string Key, string DisplayName, double Percent);

public sealed record ClaudeUsageBreakdown(
    DateTimeOffset? AsOf,
    DateTimeOffset? WindowStartedAt,
    IReadOnlyList<ClaudeUsageBreakdownRow> Rows);
