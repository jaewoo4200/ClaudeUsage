using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Flyout;

namespace ClaudeUsage.Windows.Tests;

public sealed class FlyoutSectionsTests
{
    [Fact]
    public void TheCompanionComesFirstAndThenEveryVisibleProvider() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings(gemini: true)).Show();
        var sections = host.Window.ProviderSections;

        var companion = Assert.IsType<CompanionPanel>(sections.Children[0]);
        Assert.Equal(CompanionPresentationMode.Summary, companion.Layout);
        Assert.Equal(
            [UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini],
            sections.Sections.Select(section => section.Provider));
        Assert.Equal([false, true, true], sections.Sections.Select(section => section.HasDivider));
    });

    [Fact]
    public void SwitchingAProviderOffOnlyRemovesItsOwnSection() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings(gemini: true)).Show();
        var before = host.Window.ProviderSections.Sections;

        host.Settings.ClaudeVisible = false;
        host.Settle();

        var codexAndGemini = host.Window.ProviderSections.Sections;
        Assert.Equal(before.Skip(1), codexAndGemini);
        Assert.Equal([false, true], codexAndGemini.Select(section => section.HasDivider));

        host.Settings.ClaudeVisible = true;
        host.Settle();

        var all = host.Window.ProviderSections.Sections;
        Assert.Equal(UsageProvider.Claude, all[0].Provider);
        Assert.NotSame(before[0], all[0]);
        Assert.Equal(before.Skip(1), all.Skip(1));
        Assert.Equal([false, true, true], all.Select(section => section.HasDivider));
    });

    [Fact]
    public void NewReadingsKeepTheRowsTheOpenMixAndTheScrollPosition() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings(ThemeKind.Daangn, gemini: true)).Show();
        var sections = host.Window.ProviderSections.Sections;
        var claude = sections[0].Metrics;
        var week = host.OpenBreakdown();
        var rows = claude.Rows().ToArray();
        host.Scroll.ScrollToVerticalOffset(150);
        host.Settle();

        var height = host.Window.ProviderSections.ActualHeight;

        host.Store.IsRefreshing = true;
        host.Settle();
        Assert.Equal(height, host.Window.ProviderSections.ActualHeight);
        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(
            fiveHour: 91,
            breakdown: host.Store.ClaudeWeeklyBreakdown));
        host.Store.IsRefreshing = false;
        host.Settle();

        Assert.Equal(sections, host.Window.ProviderSections.Sections);
        Assert.Equal(rows, claude.Rows());
        Assert.StartsWith(L10n.T("five_hour", AppLanguage.English) + ", 91%", UIElementAutomationPeer.CreatePeerForElement(rows[0]).GetName());
        Assert.Contains(week, rows);
        Assert.Single(WpfTestHost.Descendants<BreakdownLegend>(week));
        Assert.Equal(150, host.Scroll.VerticalOffset);
        Assert.Equal(height, host.Window.ProviderSections.ActualHeight);
    });

    [Fact]
    public void AStateWithoutRowsShowsItsNoticeInTheSamePlace() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings()).Show();
        var claude = host.Window.ProviderSections.Sections[0];
        var notice = Assert.Single(WpfTestHost.Descendants<ProviderNoticeView>(claude));
        Assert.Equal(Visibility.Collapsed, notice.Visibility);
        Assert.Equal(0, notice.ActualHeight);

        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        host.Settle();

        Assert.True(notice.IsVisible);
        Assert.False(claude.Metrics.IsVisible);
        host.Click(Assert.Single(WpfTestHost.Descendants<Button>(notice), button => button.IsVisible));
        Assert.Equal([nameof(IAppActions.OpenClaudeLogin)], host.Calls);

        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude());
        host.Settle();

        Assert.False(notice.IsVisible);
        Assert.True(claude.Metrics.IsVisible);
    });

    [Theory]
    [InlineData(UsageProvider.Claude, ProviderStatus.Error, "retry", nameof(IAppActions.Refresh))]
    [InlineData(UsageProvider.Codex, ProviderStatus.Error, "open_usage_page", nameof(IAppActions.OpenCodexUsagePage))]
    [InlineData(UsageProvider.Codex, ProviderStatus.Unavailable, "open_usage_page", nameof(IAppActions.OpenCodexUsagePage))]
    public void TheNoticeButtonDoesWhatItSays(
        UsageProvider provider,
        ProviderStatus status,
        string textKey,
        string action) => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings()).Show();
        Show(host.Store, provider, status);
        host.Settle();
        var notice = Assert.Single(WpfTestHost.Descendants<ProviderNoticeView>(host.Window), view => view.IsVisible);

        var button = Assert.Single(WpfTestHost.Descendants<Button>(notice), candidate => candidate.IsVisible);
        Assert.Equal(L10n.T(textKey, AppLanguage.English), AutomationProperties.GetName(button));
        host.Click(button);

        Assert.Equal([action], host.Calls);
    });

    [Fact]
    public void AProviderWithoutAReadingTakesLessSpaceThanItsRows() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings()).Show();
        var codex = host.Window.ProviderSections.Sections[1];
        var withRows = codex.ActualHeight;

        foreach (var status in new[] { ProviderStatus.Loading, ProviderStatus.Unavailable, ProviderStatus.Error })
        {
            Show(host.Store, UsageProvider.Codex, status);
            host.Settle();
            Assert.InRange(codex.ActualHeight, 60, withRows - 1);
        }
    });

    [Fact]
    public void TheGeminiSectionOffersToConnect() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings(gemini: true)).Show();
        var gemini = host.Window.ProviderSections.Sections[2];
        var status = Assert.Single(WpfTestHost.Descendants<GeminiConnectionStatus>(gemini));
        Assert.False(status.IsVisible);

        host.Store.Gemini = ProviderState<GeminiUsageData>.NeedsLogin;
        host.Settle();

        Assert.True(status.IsVisible);
        Assert.False(gemini.Metrics.IsVisible);
        host.Click(WpfTestHost.Descendants<Button>(status).First(button => button.IsVisible));
        Assert.Equal([nameof(IAppActions.OpenGeminiConnection)], host.Calls);
    });

    /// <summary>
    /// macOS writes "loading" and the Gemini state in its own grey, which is lighter than the
    /// secondary text of the themes. A failure of Claude has the secondary text colour.
    /// </summary>
    [Theory]
    [InlineData(AppearanceMode.Light)]
    [InlineData(AppearanceMode.Dark)]
    public void WaitingIsWrittenLighterThanAFailure(AppearanceMode appearance) => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(new AppSettings
        {
            Language = AppLanguage.English,
            Appearance = appearance,
            CodexVisible = false,
            GeminiVisible = true,
        });
        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        host.Store.Gemini = ProviderState<GeminiUsageData>.Loading;
        host.Show();
        var lighter = host.Window.FindResource("TertiaryTextBrush");
        var notice = WpfTestHost.Descendants<ProviderNoticeView>(host.Window).First(view => view.IsVisible);

        Assert.Equal([lighter], VisibleText(notice).Select(text => text.Foreground));
        Assert.Equal(
            [lighter, lighter],
            WpfTestHost.Descendants<ConnectionSpinner>(host.Window).Where(spinner => spinner.IsVisible).Select(spinner => spinner.Foreground));

        Show(host.Store, UsageProvider.Claude, ProviderStatus.Error);
        host.Store.Gemini = new ProviderState<GeminiUsageData>(
            ProviderStatus.Stale, UsageSamples.Gemini(), new LocalizedMessage("gemini_network_error"), LoginRequired: true);
        host.Settle();

        var status = WpfTestHost.Descendants<GeminiConnectionStatus>(host.Window).Single();
        Assert.All(VisibleText(notice), text => Assert.Equal(host.Window.FindResource("SecondaryTextBrush"), text.Foreground));
        Assert.Equal(4, VisibleText(status).Count);
        Assert.All(VisibleText(status), text => Assert.Equal(lighter, text.Foreground));
        Assert.All(
            WpfTestHost.Descendants<ConnectionGlyph>(status).Where(glyph => glyph.IsVisible),
            glyph => Assert.Equal(lighter, glyph.Foreground));
    });

    private static List<TextBlock> VisibleText(DependencyObject root) =>
        [.. WpfTestHost.Descendants<TextBlock>(root).Where(text => text.IsVisible)];

    [Fact]
    public void ScreenReadersHearWhichProviderIsInWhichState() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(Settings()).Show();
        var claude = host.Window.ProviderSections.Sections[0];
        var peer = UIElementAutomationPeer.CreatePeerForElement(claude);

        Assert.Equal("Claude, Signed in", peer.GetName());
        Assert.Equal(AutomationControlType.Group, peer.GetAutomationControlType());
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(claude));

        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        Assert.Equal("Claude, Loading…", peer.GetName());
    });

    [Fact]
    public void ClosedSectionsStopListening() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(Settings());
        var sections = new FlyoutSections(fixture.Context);
        var claude = sections.Sections[0];

        sections.Dispose();
        sections.Dispose();
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        fixture.Settings.GeminiVisible = true;

        Assert.Equal("Claude, Signed in", claude.AccessibleName);
        Assert.Equal(2, sections.Sections.Count);
    });

    private static void Show(UsageStore store, UsageProvider provider, ProviderStatus status)
    {
        var message = status == ProviderStatus.Error ? new LocalizedMessage("load_failed") : null;
        if (provider == UsageProvider.Claude)
        {
            store.Claude = new ProviderState<ClaudeAccountSnapshot>(status, Message: message);
        }
        else
        {
            store.Codex = new ProviderState<OpenAIUsageData>(status, Message: message);
        }
    }

    private static AppSettings Settings(ThemeKind theme = ThemeKind.Halo, bool gemini = false) => new()
    {
        Language = AppLanguage.English,
        Appearance = AppearanceMode.Light,
        Theme = theme,
        GeminiVisible = gemini,
    };
}
