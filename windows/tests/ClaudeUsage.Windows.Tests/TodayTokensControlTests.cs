using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using ClaudeUsage.Core.Cost;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class TodayTokensControlTests
{
    [Fact]
    public void TheDetailsKeepTheirSizeInEveryThemeLanguageAndContrast() => WpfTestHost.Run(() =>
    {
        foreach (var (settings, highContrast) in EveryLook())
        {
            var view = new TodayTokensView { Store = Store(settings) };
            var host = new Border { Child = view };
            TokenControlHost.ApplyResources(host, settings, highContrast);

            TokenControlHost.Layout(host);

            Assert.Equal((310d, 520d), (host.ActualWidth, host.ActualHeight));
            Assert.Equal(2_888_319.ToString("N0"), Text(view, "TotalText"));
        }
    });

    [Fact]
    public void TheCostSectionStaysCompactInEveryThemeAndLanguage() => WpfTestHost.Run(() =>
    {
        foreach (var (settings, highContrast) in EveryLook())
        {
            var section = new TodayTokenCostSection { Store = Store(settings) };
            var host = new Border { Width = 310, Padding = new Thickness(16), Child = section };
            TokenControlHost.ApplyResources(host, settings, highContrast);

            TokenControlHost.Layout(host);

            Assert.True(host.ActualHeight < 360, $"{settings.Theme} {settings.Language}: {host.ActualHeight}");
            Assert.Equal("≈ $35.79", Text(section, "TotalText"));
        }
    });

    [Fact]
    public void AWideHostGivesTheCostSectionItsWholeWidth() => WpfTestHost.Run(() =>
    {
        var settings = Settings();
        var section = new TodayTokenCostSection { Store = Store(settings) };
        TokenControlHost.ApplyResources(section, settings);

        TokenControlHost.Layout(section, width: 310);
        var narrowHeight = section.ActualHeight;
        section.Width = 700;
        TokenControlHost.Layout(section);

        Assert.Equal(700, section.ActualWidth);
        Assert.True(section.ActualHeight < narrowHeight);
    });

    [Fact]
    public void ThePopoverShowsTheLatestReportOnlyWhileTodayIsMissing() => WpfTestHost.Run(() =>
    {
        var settings = Settings();
        var store = Store(settings);
        var view = Shown(new TodayTokensView { Store = store }, settings);
        Assert.False(IsShown(view, "CodexPendingNote"));
        Assert.False(IsShown(view, "LatestCodexReport"));

        store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex(todayTokens: null));
        view.Store = null;
        view.Store = store;
        view.UpdateLayout();

        Assert.True(IsShown(view, "CodexPendingNote"));
        Assert.True(IsShown(view, "LatestCodexReport"));
        Assert.Contains("900 tokens", Texts(view));
    });

    [Fact]
    public void TheCostSectionFollowsItsScope() => WpfTestHost.Run(() =>
    {
        var settings = Settings();
        var section = Shown(new TodayTokenCostSection { Store = Store(settings) }, settings);
        Assert.Equal(["Codex", "Claude Code"], RowNames(section));

        section.IncludesCodex = false;
        section.UpdateLayout();

        Assert.Equal(["Claude Code"], RowNames(section));
        Assert.Equal("≈ $12.34", Text(section, "TotalText"));
    });

    [Fact]
    public void ControlsFollowTheStoreOnlyWhileTheyAreOnScreen() => WpfTestHost.Run(() =>
    {
        var settings = Settings();
        var store = Store(settings);
        var row = new TodayTokensRow { Store = store };
        var window = HiddenWindow(row, settings);
        window.Show();
        TokenControlHost.Pump();
        Assert.Equal("2.9M", Text(row, "TotalText"));

        store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(5_000_000, UsageSamples.Now);
        Assert.Equal("7.9M", Text(row, "TotalText"));

        settings.Language = AppLanguage.Korean;
        settings.UsageHistoryEnabled = false;
        Assert.Equal("일부 2.9M", Text(row, "TotalText"));
        Assert.Equal("오늘 토큰, 일부 2.9M", AutomationProperties.GetName(row.Button));

        window.Close();
        TokenControlHost.Pump();
        settings.UsageHistoryEnabled = true;
        Assert.Equal("일부 2.9M", Text(row, "TotalText"));
    });

    [Fact]
    public void PriceLinksOpenThroughTheAppAndAnnounceThemselvesFirst() => WpfTestHost.Run(() =>
    {
        var settings = Settings();
        var section = Shown(new TodayTokenCostSection { Store = Store(settings) }, settings);
        var openAI = (Hyperlink)section.FindName("OpenAILink");
        var anthropic = (Hyperlink)section.FindName("AnthropicLink");
        Assert.False(openAI.IsEnabled);
        Assert.False(anthropic.IsEnabled);

        var actions = new PriceLinkActions();
        var pagesWhenAnnounced = new List<int>();
        section.Actions = actions;
        section.LinkOpening += (_, _) => pagesWhenAnnounced.Add(actions.OpenedPages.Count);
        Assert.True(openAI.IsEnabled);
        openAI.DoClick();
        anthropic.DoClick();

        Assert.Equal(
            [new Uri(TokenCostPricing.OpenAIUrl), new Uri(TokenCostPricing.AnthropicUrl)],
            actions.OpenedPages);
        Assert.All(actions.OpenedPages, page => Assert.Equal(Uri.UriSchemeHttps, page.Scheme));
        Assert.Equal([0, 1], pagesWhenAnnounced);
    });

    [Fact]
    public void AScreenReaderHearsEachProviderAsOneSentence() => WpfTestHost.Run(() =>
    {
        var settings = Settings();
        var view = Shown(new TodayTokensView { Store = Store(settings) }, settings);

        var peers = TokenControlHost.Descendants<SingleElementPanel>(view)
            .Select(panel => UIElementAutomationPeer.CreatePeerForElement(panel))
            .ToArray();

        Assert.Equal(
            [
                $"Claude, {12_400:N0}, Claude Code on this PC · includes cache",
                $"Codex, {2_875_919:N0}, Codex account · server daily totals",
                "Codex, ≈ $23.45, 20 priced · 3 unpriced · partial records",
                "Claude Code, ≈ $12.34, 10 priced · 2 unpriced · partial records",
            ],
            peers.Select(peer => peer.GetName()));
        Assert.All(peers, peer => Assert.True(peer.IsControlElement() && peer.IsContentElement()));
        Assert.All(peers, peer => Assert.Null(peer.GetChildren()));
        Assert.Equal("today-token-cost-section", AutomationProperties.GetAutomationId(
            TokenControlHost.Descendants<TodayTokenCostSection>(view).Single()));
    });

    [Fact]
    public void KoreanWrapsBetweenWordsAndKeepsItsPlainTextForScreenReaders() => WpfTestHost.Run(() =>
    {
        const string Sentence = "최대 5분 간격으로 갱신합니다.";
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 10 };
        WholeWordText.SetText(block, Sentence);

        Assert.Equal(Sentence, block.Text.Replace("\u2060", string.Empty));
        Assert.Contains("간\u2060격\u2060으\u2060로 갱", block.Text);
        Assert.Equal(Sentence, AutomationProperties.GetName(block));
        Assert.Equal("Only priced requests", WholeWordText.Join("Only priced requests"));

        // Room for one word per line and no more: broken words would need more lines.
        var words = Sentence.Split(' ').Select(word =>
        {
            var single = new TextBlock { FontSize = 10, Text = word };
            TokenControlHost.Layout(single);
            return single.ActualWidth;
        });
        TokenControlHost.Layout(block, words.Max() + 1);
        var lineHeight = block.FontSize * block.FontFamily.LineSpacing;
        Assert.InRange(block.ActualHeight / lineHeight, 2.5, 4.5);
    });

    [Fact]
    public void ALongLabelWrapsButItsValueKeepsItsWidthOnTheFirstLine() => WpfTestHost.Run(() =>
    {
        var label = new TextBlock { FontSize = 14, Text = "A label with many words", TextWrapping = TextWrapping.Wrap };
        var value = new TextBlock { FontSize = 10, Text = "2,888,319" };
        var row = new BaselineRow { Children = { label, value } };
        TokenControlHost.Layout(row);
        var valueWidth = value.ActualWidth;
        var lineHeight = label.ActualHeight;

        row.Width = 130;
        TokenControlHost.Layout(row);

        Assert.True(label.ActualHeight > lineHeight);
        Assert.Equal(valueWidth, value.ActualWidth);
        var labelTop = label.TranslatePoint(default, row).Y;
        var valueTop = value.TranslatePoint(default, row);
        Assert.Equal(labelTop + label.BaselineOffset, valueTop.Y + value.BaselineOffset, 3);
        Assert.Equal(130, valueTop.X + value.ActualWidth, 3);
    });

    [Theory]
    [InlineData(200, 1.0, false)]
    [InlineData(0.9, 0.9, false)]
    [InlineData(0.5, 0.78, true)]
    public void AValueShrinksToItsLimitBeforeItIsTrimmed(double room, double scale, bool isTrimmed) =>
        WpfTestHost.Run(() =>
        {
            var text = new TextBlock { FontSize = 10, Text = "Partial 2.9M", TextTrimming = TextTrimming.CharacterEllipsis };
            TokenControlHost.Layout(text);
            var wanted = text.ActualWidth;
            var available = room > 1 ? room : wanted * room;
            var shrinking = new ShrinkingText { Child = text };

            TokenControlHost.Layout(shrinking, available);

            Assert.Equal(scale, text.RenderTransform.Value.M11, 2);
            Assert.Equal(isTrimmed, text.ActualWidth < wanted - 0.5);
            Assert.True(shrinking.DesiredSize.Width <= available + 0.01);
        });

    private static AppSettings Settings(AppLanguage language = AppLanguage.English) => new()
    {
        Language = language,
        Appearance = AppearanceMode.Light,
        UsageHistoryEnabled = true,
    };

    private static UsageStore Store(AppSettings settings)
    {
        var store = new UsageStore(settings, new ManualTimeProvider(UsageSamples.Now));
        TokenControlHost.LoadBoth(store);
        return store;
    }

    private static IEnumerable<(AppSettings Settings, bool HighContrast)> EveryLook()
    {
        foreach (var language in Enum.GetValues<AppLanguage>())
        {
            foreach (var theme in TokenControlHost.Themes)
            {
                foreach (var appearance in new[] { AppearanceMode.Light, AppearanceMode.Dark })
                {
                    var settings = Settings(language);
                    settings.Theme = theme;
                    settings.Appearance = appearance;
                    yield return (settings, false);
                }
            }

            yield return (Settings(language), true);
        }
    }

    private static T Shown<T>(T control, AppSettings settings)
        where T : FrameworkElement
    {
        TokenControlHost.ApplyResources(control, settings);
        TokenControlHost.Layout(control, width: 310);
        return control;
    }

    private static Window HiddenWindow(UIElement content, AppSettings settings)
    {
        var window = new Window
        {
            Width = 260,
            Height = 80,
            Opacity = 0,
            AllowsTransparency = true,
            WindowStyle = WindowStyle.None,
            ShowActivated = false,
            ShowInTaskbar = false,
            Content = content,
        };
        TokenControlHost.ApplyResources(window, settings);
        return window;
    }

    /// <summary>Whether the element takes part in layout, which works without a window.</summary>
    private static bool IsShown(FrameworkElement control, string name) =>
        control.FindName(name) is UIElement { Visibility: Visibility.Visible, RenderSize.Height: > 0 };

    private static string Text(FrameworkElement control, string name) =>
        ((TextBlock)control.FindName(name)).Text;

    private static IEnumerable<string> Texts(DependencyObject root) =>
        TokenControlHost.Descendants<TextBlock>(root).Select(block => block.Text);

    private static IEnumerable<string> RowNames(TodayTokenCostSection section) =>
        TokenControlHost.Descendants<SingleElementPanel>(section)
            .Select(panel => ((TodayTokenCostRow)panel.DataContext).Name);
}
