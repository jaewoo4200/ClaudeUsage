using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Design;

/// <summary>One service of the Claude weekly mix as a coloured part of a gauge.</summary>
public readonly record struct GaugeSegment(string Key, double Percent, MediaColor Color)
{
    public static IReadOnlyList<GaugeSegment> From(ClaudeUsageBreakdown? breakdown, bool dark) =>
        breakdown is null
            ? []
            : [.. breakdown.Rows.Select(row => new GaugeSegment(row.Key, row.Percent, GaugePalette.Segment(row.Key, dark)))];

    /// <summary>Rounded server percentages can add up to 101; this keeps every segment inside the gauge.</summary>
    public static double Denominator(IEnumerable<double> percents) => Math.Max(100, percents.Sum());

    /// <summary>Consecutive start and length pairs that together cover <paramref name="total"/>.</summary>
    public static IEnumerable<(GaugeSegment Segment, double Start, double Length)> Spread(
        IReadOnlyList<GaugeSegment> segments,
        double total)
    {
        var denominator = Denominator(segments.Select(segment => segment.Percent));
        var start = 0d;
        foreach (var segment in segments)
        {
            var length = total * segment.Percent / denominator;
            yield return (segment, start, length);
            start += length;
        }
    }

    public static string ServiceName(ClaudeUsageBreakdownRow row, AppLanguage language, bool compact = true) =>
        row.Key switch
        {
            "claude_code" => compact ? "Code" : "Claude Code",
            "chat" => L10n.T("breakdown_chats", language),
            "cowork" => "Cowork",
            "other" => L10n.T("breakdown_other", language),
            _ => row.DisplayName,
        };
}
