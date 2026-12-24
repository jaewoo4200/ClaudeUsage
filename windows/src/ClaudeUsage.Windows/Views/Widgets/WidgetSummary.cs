using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>The next limit that starts again. The visible time is written from this every second.</summary>
internal sealed record WidgetNextReset(string ProviderName, DateTimeOffset ResetsAt, bool IsWeekly);

/// <summary>The values of the overview in the horizontal widget, except for the tokens of today.</summary>
/// <param name="Headroom">What is left of the most used limit.</param>
/// <param name="Level">Colours the headroom mark.</param>
/// <param name="NextReset">Null when no visible limit has a reset time in the future.</param>
/// <param name="ResetPasses">Null hides the row: Codex is hidden or did not report any.</param>
/// <param name="RecentActivity">The last hour in the local history.</param>
internal sealed record WidgetSummary(
    string Headroom,
    UsageLevel Level,
    WidgetNextReset? NextReset,
    string? ResetPasses,
    string RecentActivity)
{
    /// <summary>A slower pace is shown as no change.</summary>
    private const double SmallestPercentPerHour = 0.05;

    public static WidgetSummary From(UsageStore store, UsageTrend trend)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(trend);
        var pressure = store.HistorySnapshot().Pressure;
        return new WidgetSummary(
            pressure is { } highest
                ? UsageStore.RoundedPercent(Math.Max(0, 100 - highest)) + "%"
                : UsageCountdownFormatter.UnavailableText,
            UsageLevels.Of(pressure ?? 0),
            FindNextReset(store),
            ResetPassText(store),
            RecentActivityText(store.Settings, trend));
    }

    private static WidgetNextReset? FindNextReset(UsageStore store)
    {
        var now = store.Now;
        return store.Settings.VisibleProviders
            .SelectMany(store.MetricsFor, (provider, metric) => (Provider: provider, Metric: metric))
            .Where(candidate => candidate.Metric.ResetsAt > now)
            .OrderBy(candidate => candidate.Metric.ResetsAt)
            .Select(candidate => new WidgetNextReset(
                ProviderHeaderState.NameOf(candidate.Provider),
                candidate.Metric.ResetsAt!.Value,
                candidate.Metric.IsWeekly))
            .FirstOrDefault();
    }

    private static string? ResetPassText(UsageStore store)
    {
        if (!store.Settings.CodexVisible || store.Codex.Usage?.RateLimitResetCredits is not { } passes)
        {
            return null;
        }

        var language = store.Settings.Language;
        var count = passes.UsableCount(store.Now);
        if (count <= 0)
        {
            return L10n.T("widget_reset_credits_none", language);
        }

        if (passes.EarliestExpiry(store.Now) is not { } expiry)
        {
            return L10n.Format("widget_reset_credits_count", language, count);
        }

        var day = expiry.ToLocalTime();
        return L10n.Format("widget_reset_credits_expiry", language, count, day.Month, day.Day);
    }

    private static string RecentActivityText(AppSettings settings, UsageTrend trend)
    {
        var language = settings.Language;
        if (!settings.UsageHistoryEnabled)
        {
            return L10n.T("widget_history_off", language);
        }

        if (trend.ResetDetected)
        {
            return L10n.T("widget_reset_detected", language);
        }

        if (trend.RecentTokenDelta is > 0 and var tokens)
        {
            return L10n.Format("widget_recent_tokens_value", language, TokenCountFormatter.Compact(tokens));
        }

        if (trend.PercentPerHour is > SmallestPercentPerHour and var rate)
        {
            return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"+{rate:F1}%p");
        }

        return L10n.T(trend.Points.Count > 1 ? "widget_no_recent_change" : "widget_collecting_history", language);
    }
}
