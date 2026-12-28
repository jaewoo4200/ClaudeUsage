using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views.Flyout;

internal enum ProviderNoticeKind
{
    None,
    Loading,
    Message,

    /// <summary>A text with one wide button below it.</summary>
    Action,

    /// <summary>A warning sign and a text with a small button next to it.</summary>
    Error,
}

internal enum ProviderNoticeCommand
{
    None,
    SignInToClaude,
    Retry,
    OpenCodexUsagePage,
}

/// <summary>What a provider section says instead of usage rows.</summary>
/// <param name="Command">What the button of the notice does.</param>
internal sealed record ProviderNotice(
    ProviderNoticeKind Kind,
    string Text = "",
    ProviderNoticeCommand Command = ProviderNoticeCommand.None,
    string ButtonText = "")
{
    public static ProviderNotice None { get; } = new(ProviderNoticeKind.None);

    /// <summary>Gemini has none, because <c>GeminiConnectionStatus</c> explains its states.</summary>
    public static ProviderNotice For(UsageStore store, UsageProvider provider)
    {
        ArgumentNullException.ThrowIfNull(store);
        return provider switch
        {
            UsageProvider.Claude => ForClaude(store),
            UsageProvider.Codex => ForCodex(store),
            _ => None,
        };
    }

    private static ProviderNotice ForClaude(UsageStore store)
    {
        var language = store.Settings.Language;
        return store.Claude.Status switch
        {
            ProviderStatus.Loaded => None,
            ProviderStatus.Loading => Loading(language),
            ProviderStatus.NeedsLogin => new ProviderNotice(
                ProviderNoticeKind.Action,
                L10n.T("login_desc", language),
                ProviderNoticeCommand.SignInToClaude,
                L10n.T("login_action", language)),
            _ => new ProviderNotice(
                ProviderNoticeKind.Error,
                FailureText(store, UsageProvider.Claude),
                ProviderNoticeCommand.Retry,
                L10n.T("retry", language)),
        };
    }

    private static ProviderNotice ForCodex(UsageStore store)
    {
        var language = store.Settings.Language;
        return store.Codex.Status switch
        {
            ProviderStatus.Loaded => store.MetricsFor(UsageProvider.Codex).Count > 0
                ? None
                : new ProviderNotice(ProviderNoticeKind.Message, L10n.T("usage_unavailable", language)),
            ProviderStatus.Loading => Loading(language),
            ProviderStatus.Unavailable => OpenUsagePage(L10n.T("openai_connect_desc", language), language),
            _ => OpenUsagePage(FailureText(store, UsageProvider.Codex), language),
        };
    }

    private static ProviderNotice Loading(AppLanguage language) =>
        new(ProviderNoticeKind.Loading, L10n.T("loading", language));

    private static ProviderNotice OpenUsagePage(string text, AppLanguage language) => new(
        ProviderNoticeKind.Action,
        text,
        ProviderNoticeCommand.OpenCodexUsagePage,
        L10n.T("open_usage_page", language));

    private static string FailureText(UsageStore store, UsageProvider provider) =>
        store.ErrorTextOf(provider) ?? L10n.T("load_failed", store.Settings.Language);
}
