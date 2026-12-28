using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Design;

/// <summary>The short remark on the flyout cards of the Daangn and Hybrid themes.</summary>
public static class UsageComment
{
    private const double RelaxedBelow = 30;

    /// <returns>Empty for themes whose cards show no remark.</returns>
    public static string For(ThemeKind theme, double utilization, bool isWeekly, AppLanguage language) =>
        KeyFor(theme, utilization, isWeekly) is { } key ? L10n.T(key, language) : string.Empty;

    private static string? KeyFor(ThemeKind theme, double utilization, bool isWeekly) => theme switch
    {
        ThemeKind.Daangn => utilization switch
        {
            < RelaxedBelow => "comment_relaxed",
            < UsageLevels.WarningThreshold => "comment_moderate",
            < UsageLevels.DangerThreshold => isWeekly ? "comment_slow_down_week" : "comment_slow_down_window",
            _ => isWeekly ? "comment_almost_done_week" : "comment_almost_done_window",
        },
        ThemeKind.Hybrid => utilization switch
        {
            < RelaxedBelow => "comment_h_plenty",
            < UsageLevels.WarningThreshold => "comment_h_pace",
            < UsageLevels.DangerThreshold => "comment_h_slow",
            _ => "comment_h_limit",
        },
        _ => null,
    };
}
