using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using ClaudeUsage.Windows.Views.Flyout;
using Microsoft.Web.WebView2.Core;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Korean wraps between words, as on macOS, wherever a text can need a second line.</summary>
public sealed class KoreanWrappingTests
{
    private static readonly AppSettings Settings = new()
    {
        Language = AppLanguage.Korean,
        Appearance = AppearanceMode.Light,
        Theme = ThemeKind.Daangn,
    };

    [Fact]
    public void WpfItselfBreaksInsideWords() => WpfTestHost.Run(() =>
    {
        var text = new TextBlock { Text = "가나다라마바사아자차카타파하", TextWrapping = TextWrapping.Wrap };
        var host = new Border { Child = text };
        ConnectRendering.Layout(host, 60);

        Assert.NotEmpty(KoreanLines.SplitWords(host));
    });

    [Theory]
    [InlineData(BrowserSessionProvider.Claude, false)]
    [InlineData(BrowserSessionProvider.Claude, true)]
    [InlineData(BrowserSessionProvider.Gemini, false)]
    [InlineData(BrowserSessionProvider.Gemini, true)]
    public void TheConnectionFormDoes(
        BrowserSessionProvider provider,
        bool isManual) => ConnectUiThread.Run(async () =>
    {
        var source = new FakeConnectionSource { OnDiscover = _ => [FirefoxStore] };
        var model = new BrowserConnectionModel(
            provider, source, new BrowserSessionImporter(source), (_, _, _, _) => Task.CompletedTask);
        var form = new BrowserConnectionForm(
            model, Settings, new BrowserConnectionFormActions(DisableRecovery: () => { }), _ => { })
        {
            Recovery = new BrowserConnectionRecovery(Approved(), Attempt(), L10n.T("gemini_response_changed", AppLanguage.Korean)),
        };
        await model.ReloadProfilesAsync();
        model.Manual = isManual;
        var host = ConnectRendering.Host(form, Settings);
        KoreanLines.AssertWholeWords(host);

        foreach (var key in LongMessages())
        {
            model.Message = new LocalizedMessage(key);
            host.UpdateLayout();
            KoreanLines.AssertWholeWords(host);
        }
    });

    [Fact]
    public void TheGeminiStatusDoes() => ConnectUiThread.Run(() =>
    {
        var connection = new FakeGeminiConnection
        {
            RecoveryAttemptSummary = Attempt(),
            RefreshFailureSummary = L10n.T("gemini_response_changed", AppLanguage.Korean),
        };
        using var fixture = new SurfaceFixture(Settings);
        foreach (var key in LongMessages())
        {
            fixture.Store.Gemini = ProviderState<GeminiUsageData>.Failed(new LocalizedMessage(key));
            var context = new GeminiStatusContext(fixture.Store, connection, fixture.Actions);
            var details = ConnectRendering.Host(new GeminiConnectionDetails(context), Settings);
            KoreanLines.AssertWholeWords(details);

            var status = ConnectRendering.Host(new GeminiConnectionStatus(context, isCompact: true), Settings);
            ConnectRendering.Layout(status, 208);
            KoreanLines.AssertWholeWords(status);
        }
    });

    [Fact]
    public void TheSignInWindowsDo() => ConnectUiThread.Run(async () =>
    {
        using var folder = new TemporaryFolder();
        var noBrowser = Task.FromException<CoreWebView2Environment>(
            new InvalidOperationException("No browser starts in this test."));
        var gemini = new GeminiSignInWindow(
            new GeminiWebViewProfile(folder.PathOf("gemini"), _ => noBrowser),
            Settings,
            new Uri("https://gemini.google.com/usage?authuser=0"));
        var claude = new ClaudeLoginWindow(new MemoryClaudeCookieStore(), Settings, UnusedImport(), _ => noBrowser);

        // The browser that does not start gives the Gemini window its longest text.
        gemini.ShowActivated = false;
        gemini.Show();
        await gemini.Released;
        foreach (var window in new Window[] { gemini, claude })
        {
            window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(Settings));
            var surface = (Grid)window.FindName("LoginSurface");
            for (var width = 460; width <= 520; width += 10)
            {
                surface.Width = width;
                ConnectRendering.Layout(surface);
                KoreanLines.AssertWholeWords(surface);
            }

            Assert.DoesNotContain('\u2060', (string)((TextBlock)window.FindName("StatusText")).ToolTip);
            window.Close();
        }
    });

    [Fact]
    public void TheUpdatePromptDoes() => ConnectUiThread.Run(() =>
    {
        var window = new UpdatePromptWindow(Settings, "1.8.2", new AvailableUpdate(
            new ReleaseVersion(1, 9, 0), "windows-v1.9.0", new Uri("https://github.com/jaewoo4200/ClaudeUsage/releases")));
        window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(Settings));
        var content = (FrameworkElement)window.Content;

        ConnectRendering.Layout(content, window.Width);

        KoreanLines.AssertWholeWords(content);
        window.Close();
    });

    [Fact]
    public void TheEmptyHistoryDoes() => ConnectUiThread.Run(() =>
    {
        using var fixture = new HistoryDashboardFixture(AppLanguage.Korean);
        fixture.Settings.UsageHistoryEnabled = false;
        using var viewModel = fixture.CreateViewModel();
        var window = new UsageHistoryDashboardWindow(viewModel, () => { });
        window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(fixture.Settings));
        var surface = (Grid)window.FindName("HistorySurface");
        foreach (var width in new[] { 640, 700, 760 })
        {
            surface.Width = width;
            ConnectRendering.Layout(surface);
            KoreanLines.AssertWholeWords(surface);
        }

        window.Close();
    });

    [Fact]
    public void TheWeeklyMixDoes() => WpfTestHost.Run(() =>
    {
        var mix = new ClaudeUsageBreakdown(
            UsageSamples.Now,
            null,
            [new ClaudeUsageBreakdownRow("claude_code", "Claude Code", 80), new ClaudeUsageBreakdownRow("other", "Other", 20)]);
        foreach (var isCompact in new[] { true, false })
        {
            var view = new UsageBreakdownView(isCompact, includesProvider: true);
            view.Show(mix, AppLanguage.Korean);
            var host = ConnectRendering.Host(view, Settings);
            for (var width = 130; width <= 210; width += 10)
            {
                ConnectRendering.Layout(host, width);
                KoreanLines.AssertWholeWords(host);
            }
        }

        var legend = new BreakdownLegend(mix, 50, DesignTokens.Resolve(ThemeKind.Daangn, dark: false), AppLanguage.Korean);
        var help = Assert.IsType<System.Windows.Controls.ToolTip>(legend.ToolTip);
        ConnectRendering.Layout(help);
        KoreanLines.AssertWholeWords(help);
    });

    [Fact]
    public void TheCompanionDoes() => WpfTestHost.Run(() =>
    {
        var messages = L10n.Keys.Where(key => key.StartsWith("pet_message_", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(messages);
        foreach (var mode in Enum.GetValues<CompanionPresentationMode>())
        {
            var control = new CompanionControl { PresentationMode = mode };
            var host = ConnectRendering.Host(control, Settings);
            foreach (var key in messages)
            {
                control.BubbleText = L10n.T(key, AppLanguage.Korean);
                ConnectRendering.Layout(host, mode == CompanionPresentationMode.Summary ? 298 : 204);
                KoreanLines.AssertWholeWords(host);
            }
        }
    });

    [Fact]
    public void TheNoticesOfTheFlyoutDo() => WpfTestHost.Run(() =>
    {
        var view = new ProviderNoticeView(new RecordingAppActions());
        var host = ConnectRendering.Host(view, Settings);
        foreach (var kind in Enum.GetValues<ProviderNoticeKind>())
        {
            foreach (var key in LongMessages())
            {
                view.Show(new ProviderNotice(kind, L10n.T(key, AppLanguage.Korean), ProviderNoticeCommand.Retry, "다시 시도"));
                ConnectRendering.Layout(host, 318);
                KoreanLines.AssertWholeWords(host);
            }
        }
    });

    /// <summary>The longest texts a connection or a reading can fail with.</summary>
    private static string[] LongMessages() =>
    [
        .. L10n.Keys
            .Where(key => key.StartsWith("gemini_", StringComparison.Ordinal)
                || key.StartsWith("browser_", StringComparison.Ordinal)
                || key.StartsWith("login_", StringComparison.Ordinal))
            .Where(key => !L10n.T(key, AppLanguage.Korean).Contains('{'))
            .OrderByDescending(key => L10n.T(key, AppLanguage.Korean).Length)
            .Take(8),
    ];

    private static string Attempt() => L10n.Format(
        "gemini_recovery_attempt",
        AppLanguage.Korean,
        "14:05",
        L10n.T("gemini_recovery_readFailed", AppLanguage.Korean));
}
