using System.Text.Json;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Parsing;

/// <summary>Reads <c>seven_day_breakdown</c>, the service mix of the consumed weekly usage.</summary>
internal static class ClaudeBreakdownParser
{
    private const double WholePercent = 100;

    /// <summary>
    /// Null without a list of rows. Unreadable rows are skipped, the first row of a key wins and
    /// the order is kept.
    /// </summary>
    public static ClaudeUsageBreakdown? Parse(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("rows", out var rows)
            || rows.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return new ClaudeUsageBreakdown(
            element.ReadTimestamp("as_of"),
            element.ReadTimestamp("window_started_at"),
            Array.AsReadOnly(rows.EnumerateArray()
                .Select(ReadRow)
                .OfType<ClaudeUsageBreakdownRow>()
                .DistinctBy(row => row.Key, StringComparer.Ordinal)
                .ToArray()));
    }

    private static ClaudeUsageBreakdownRow? ReadRow(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object
            || row.ReadString("key") is not { } key
            || string.IsNullOrWhiteSpace(key)
            || row.ReadNumber("percent") is not { } percent
            || percent is < 0 or > WholePercent)
        {
            return null;
        }

        var name = row.ReadString("display_name");
        return new ClaudeUsageBreakdownRow(
            key,
            string.IsNullOrWhiteSpace(name) ? key : name.Trim(),
            percent);
    }
}
