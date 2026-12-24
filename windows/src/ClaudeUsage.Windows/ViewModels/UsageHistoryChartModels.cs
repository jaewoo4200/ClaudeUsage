using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Brush = System.Windows.Media.Brush;

namespace ClaudeUsage.Windows.ViewModels;

public enum UsageHistoryRange
{
    Hour,
    Day,
    Week,
    TwoWeeks,
}

public enum UsageHistoryProviderScope
{
    All,
    Claude,
    Codex,
    Gemini,
}

public static class UsageHistoryChoiceExtensions
{
    public static TimeSpan Interval(this UsageHistoryRange range) => range switch
    {
        UsageHistoryRange.Hour => TimeSpan.FromHours(1),
        UsageHistoryRange.Day => TimeSpan.FromDays(1),
        UsageHistoryRange.Week => TimeSpan.FromDays(7),
        UsageHistoryRange.TwoWeeks => TimeSpan.FromDays(14),
        _ => throw new ArgumentOutOfRangeException(nameof(range), range, null),
    };

    public static bool Includes(this UsageHistoryProviderScope scope, UsageProvider provider) =>
        scope switch
        {
            UsageHistoryProviderScope.All => true,
            UsageHistoryProviderScope.Claude => provider == UsageProvider.Claude,
            UsageHistoryProviderScope.Codex => provider == UsageProvider.Codex,
            UsageHistoryProviderScope.Gemini => provider == UsageProvider.Gemini,
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
        };
}

public sealed record UsageHistoryOption<T>(T Value, string Label)
{
    /// <summary>Screen readers announce a segment by this text.</summary>
    public override string ToString() => Label;
}

public sealed record UsageHistoryChartPoint(DateTimeOffset Timestamp, double Utilization);

public sealed record UsageHistoryChartSeries(
    string Id,
    string Label,
    UsageProvider Provider,
    Brush Brush,
    IReadOnlyList<UsageHistoryChartPoint> Points);
