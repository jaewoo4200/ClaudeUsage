using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Flyout;

namespace ClaudeUsage.Windows.Tests;

public sealed class ProviderNoticeTests
{
    [Fact]
    public void AConnectedProviderNeedsNoNotice()
    {
        using var store = Store();
        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude());
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());

        Assert.All(
            Enum.GetValues<UsageProvider>(),
            provider => Assert.Equal(ProviderNotice.None, ProviderNotice.For(store, provider)));
    }

    [Theory]
    [InlineData(AppLanguage.English)]
    [InlineData(AppLanguage.Korean)]
    public void ClaudeExplainsEachStateInTheLanguageOfTheApp(AppLanguage language)
    {
        using var store = Store(language);

        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        Assert.Equal(
            new ProviderNotice(ProviderNoticeKind.Loading, L10n.T("loading", language)),
            ProviderNotice.For(store, UsageProvider.Claude));

        store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        Assert.Equal(
            new ProviderNotice(
                ProviderNoticeKind.Action,
                L10n.T("login_desc", language),
                ProviderNoticeCommand.SignInToClaude,
                L10n.T("login_action", language)),
            ProviderNotice.For(store, UsageProvider.Claude));

        store.Claude = ProviderState<ClaudeAccountSnapshot>.Failed(new LocalizedMessage("load_failed", " (503)"));
        Assert.Equal(
            new ProviderNotice(
                ProviderNoticeKind.Error,
                L10n.T("load_failed", language) + " (503)",
                ProviderNoticeCommand.Retry,
                L10n.T("retry", language)),
            ProviderNotice.For(store, UsageProvider.Claude));
    }

    [Fact]
    public void CodexOffersItsUsagePageWhenItCannotBeRead()
    {
        using var store = Store();

        store.Codex = ProviderState<OpenAIUsageData>.Loading;
        Assert.Equal(ProviderNoticeKind.Loading, ProviderNotice.For(store, UsageProvider.Codex).Kind);

        store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
        Assert.Equal(
            CodexPage(L10n.T("openai_connect_desc", AppLanguage.English)),
            ProviderNotice.For(store, UsageProvider.Codex));

        store.Codex = ProviderState<OpenAIUsageData>.Failed(new LocalizedMessage("load_failed"));
        Assert.Equal(
            CodexPage(L10n.T("load_failed", AppLanguage.English)),
            ProviderNotice.For(store, UsageProvider.Codex));
    }

    [Fact]
    public void CodexWithoutAnyLimitSaysSo()
    {
        using var store = Store();
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(new OpenAIUsageData("free", null, null, []));

        Assert.Equal(
            new ProviderNotice(ProviderNoticeKind.Message, L10n.T("usage_unavailable", AppLanguage.English)),
            ProviderNotice.For(store, UsageProvider.Codex));
    }

    [Theory]
    [InlineData(ProviderStatus.NeedsLogin)]
    [InlineData(ProviderStatus.Error)]
    [InlineData(ProviderStatus.Stale)]
    public void GeminiExplainsItselfElsewhere(ProviderStatus status)
    {
        using var store = Store();
        store.Gemini = new ProviderState<GeminiUsageData>(status);

        Assert.Equal(ProviderNotice.None, ProviderNotice.For(store, UsageProvider.Gemini));
    }

    private static ProviderNotice CodexPage(string text) => new(
        ProviderNoticeKind.Action,
        text,
        ProviderNoticeCommand.OpenCodexUsagePage,
        L10n.T("open_usage_page", AppLanguage.English));

    private static UsageStore Store(AppLanguage language = AppLanguage.English) =>
        new(new AppSettings { Language = language }, new ManualTimeProvider(UsageSamples.Now));
}
