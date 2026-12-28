using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>One provider: its name and count, with where the count comes from below.</summary>
public sealed record TodayTokenProviderRow(string Name, string Value, string Source)
{
    public string AccessibleName => $"{Name}, {Value}, {Source}";
}

/// <summary>The newest Codex day the server did report, shown while today is missing.</summary>
public sealed record LatestCodexReport(string Caption, string Value)
{
    public string AccessibleName => $"{Caption}, {Value}";
}

/// <summary>Everything the token details show above the cost section, at one moment.</summary>
public sealed record TodayTokensViewModel(
    string Total,
    IReadOnlyList<TodayTokenProviderRow> Providers,
    bool IsCodexPending,
    LatestCodexReport? LatestCodexReport)
{
    public static TodayTokensViewModel From(UsageStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var language = store.Settings.Language;
        var summary = store.TodayTokens();
        return new TodayTokensViewModel(
            summary.Total is { } total
                ? TodayTokenText.Grouped(total)
                : TodayTokenText.DisplayTotal(summary, language),
            [.. ProviderRows(summary, store.Settings)],
            summary.Codex.Status == TodayTokenStatus.Pending,
            summary.Codex.Count is null ? LatestReport(summary.LatestCodexBucket, language) : null);
    }

    private static IEnumerable<TodayTokenProviderRow> ProviderRows(
        TodayTokenSummary summary,
        AppSettings settings)
    {
        var language = settings.Language;
        if (summary.Claude.Status != TodayTokenStatus.Hidden)
        {
            yield return new TodayTokenProviderRow(
                "Claude",
                TodayTokenText.StateValue(summary.Claude, language),
                L10n.T("today_tokens_claude_source", language));
        }

        if (summary.Codex.Status != TodayTokenStatus.Hidden)
        {
            yield return new TodayTokenProviderRow(
                "Codex",
                TodayTokenText.StateValue(summary.Codex, language),
                L10n.T("today_tokens_codex_source", language));
        }

        if (settings.GeminiVisible)
        {
            yield return new TodayTokenProviderRow(
                "Gemini",
                TodayTokenText.StateValue(TodayTokenState.Unavailable, language),
                L10n.T("gemini_tokens_not_reported", language));
        }
    }

    private static LatestCodexReport? LatestReport(OpenAITokenDailyBucket? bucket, AppLanguage language) =>
        bucket is null
            ? null
            : new LatestCodexReport(
                $"{L10n.T("today_tokens_last_report", language)} · {bucket.StartDate}",
                $"{TodayTokenText.Grouped(bucket.Tokens)} {L10n.T("today_tokens_unit", language)}");
}
