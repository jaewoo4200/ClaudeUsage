using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

public static class UsageHistoryTrendExtensions
{
    /// <summary>
    /// The trend companions and widgets show: the services that are visible now, and nothing while
    /// history is off. Compute it when drawing, because both settings can change at any time.
    /// </summary>
    public static UsageTrend TrendFor(
        this UsageHistoryStore history,
        AppSettings settings,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(settings);
        return settings.UsageHistoryEnabled
            ? history.Trend(
                now,
                showClaude: settings.ClaudeVisible,
                showCodex: settings.CodexVisible,
                showGemini: settings.GeminiVisible)
            : UsageTrend.Empty;
    }
}
