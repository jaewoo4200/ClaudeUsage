using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views.Widgets;

internal enum WidgetSectionContent
{
    Rows,
    Loading,
    Message,

    /// <summary>The connection state of Gemini, in a line of fixed height.</summary>
    Status,
}

/// <summary>What stands below the header of one provider in a widget.</summary>
/// <param name="TextBrush">The resource key of the text colour.</param>
internal sealed record WidgetSectionState(
    WidgetSectionContent Content,
    string Text = "",
    string TextBrush = "TertiaryTextBrush")
{
    private static readonly WidgetSectionState Rows = new(WidgetSectionContent.Rows);
    private static readonly WidgetSectionState Loading = new(WidgetSectionContent.Loading);

    /// <summary>Rows stay while a refresh runs or fails, as long as the store keeps a reading.</summary>
    public static WidgetSectionState From(UsageStore store, UsageProvider provider)
    {
        ArgumentNullException.ThrowIfNull(store);
        return provider switch
        {
            UsageProvider.Claude => store.Claude.Usage is not null
                ? Rows
                : Empty(store.Claude.Status, "login_required", store.Settings.Language),
            UsageProvider.Codex => ForCodex(store),
            UsageProvider.Gemini => store.Gemini.Usage is not null
                ? Rows
                : new(WidgetSectionContent.Status, store.GeminiStatusText, "SecondaryTextBrush"),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
        };
    }

    private static WidgetSectionState ForCodex(UsageStore store)
    {
        var language = store.Settings.Language;
        if (!store.Codex.IsLoaded)
        {
            return Empty(store.Codex.Status, "openai_not_connected", language);
        }

        return store.MetricsFor(UsageProvider.Codex).Count > 0
            ? Rows
            : new(WidgetSectionContent.Message, L10n.T("usage_unavailable", language));
    }

    private static WidgetSectionState Empty(ProviderStatus status, string signInKey, AppLanguage language) =>
        status switch
        {
            ProviderStatus.Loading => Loading,
            ProviderStatus.Error => new(
                WidgetSectionContent.Message, L10n.T("load_failed", language), "WarningBrush"),
            _ => new(WidgetSectionContent.Message, L10n.T(signInKey, language)),
        };
}
