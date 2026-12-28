using System.Globalization;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>Turns today's token states into the words and numbers every surface shows.</summary>
public static class TodayTokenText
{
    /// <summary>
    /// The short total for one-line surfaces. A total that misses a provider says so, and a zero
    /// is only shown as a total when every provider reported it.
    /// </summary>
    public static string DisplayTotal(TodayTokenSummary summary, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (summary.Total is { } total)
        {
            return TokenCountFormatter.Compact(total);
        }

        return summary.ReportedTotal switch
        {
            > 0 and { } reported => Partial(reported, language),
            _ when summary.IsAnyPending => L10n.T("today_tokens_pending", language),
            { } reported => Partial(reported, language),
            null => L10n.T("today_tokens_unavailable", language),
        };
    }

    public static string StateValue(TodayTokenState state, AppLanguage language) => state.Status switch
    {
        TodayTokenStatus.Available => state.Count is { } tokens
            ? Grouped(tokens)
            : L10n.T("today_tokens_unavailable", language),
        TodayTokenStatus.Pending => L10n.T("today_tokens_pending", language),
        TodayTokenStatus.Disabled => L10n.T("today_tokens_disabled", language),
        TodayTokenStatus.Unavailable => L10n.T("today_tokens_unavailable", language),
        TodayTokenStatus.Hidden => L10n.T("provider_hidden", language),
        _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, null),
    };

    /// <summary>The full number, grouped the way this PC's region writes numbers.</summary>
    public static string Grouped(long tokens) => tokens.ToString("N0", CultureInfo.CurrentCulture);

    private static string Partial(long tokens, AppLanguage language) =>
        L10n.Format("today_tokens_partial", language, TokenCountFormatter.Compact(tokens));
}
