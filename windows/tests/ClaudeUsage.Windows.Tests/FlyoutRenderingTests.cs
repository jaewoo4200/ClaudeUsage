using System.Windows;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Flyout;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Draws the flyout in every look and state. Set CLAUDEUSAGE_RENDER_DIR to a folder to get the
/// pictures, for example to compare them with docs/assets/releases.
/// </summary>
public sealed class FlyoutRenderingTests
{
    [Theory]
    [InlineData(ThemeKind.Donut)]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Aura)]
    [InlineData(ThemeKind.Daangn)]
    [InlineData(ThemeKind.Toss)]
    [InlineData(ThemeKind.Hybrid)]
    public void EveryLookFitsIntoTheFlyout(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        foreach (var appearance in new[] { AppearanceMode.Light, AppearanceMode.Dark })
        {
            foreach (var language in Enum.GetValues<AppLanguage>())
            {
                for (var providers = 1; providers <= 3; providers++)
                {
                    using var host = new FlyoutTestHost(new AppSettings
                    {
                        Theme = theme,
                        Appearance = appearance,
                        Language = language,
                        CodexVisible = providers > 1,
                        GeminiVisible = providers > 2,
                    }).Show();

                    AssertNothingIsCutOff(host);
                    AssertDrawn(host, $"{theme}-{appearance}-{language}-{providers}");
                }
            }
        }
    });

    [Theory]
    [InlineData(ThemeKind.Donut)]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Aura)]
    [InlineData(ThemeKind.Daangn)]
    [InlineData(ThemeKind.Toss)]
    [InlineData(ThemeKind.Hybrid)]
    public void TheOpenMixFitsBelowItsRow(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        foreach (var language in Enum.GetValues<AppLanguage>())
        {
            using var host = new FlyoutTestHost(new AppSettings
            {
                Theme = theme,
                Appearance = language == AppLanguage.Korean ? AppearanceMode.Light : AppearanceMode.Dark,
                Language = language,
                CodexVisible = false,
            }).Show();
            var closed = host.Window.ProviderSections.ActualHeight;

            _ = host.OpenBreakdown();

            Assert.InRange(host.Window.ProviderSections.ActualHeight, closed + 25, closed + 80);
            AssertNothingIsCutOff(host);
            AssertDrawn(host, $"mix-{theme}-{language}");
        }
    });

    [Theory]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Daangn)]
    public void EveryStateFitsIntoTheFlyout(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        var failure = new LocalizedMessage("load_failed", " (503)");
        var states = new (string Name, ProviderStatus Claude, ProviderStatus Codex, ProviderStatus Gemini)[]
        {
            ("first", ProviderStatus.NeedsLogin, ProviderStatus.Unavailable, ProviderStatus.NeedsLogin),
            ("loading", ProviderStatus.Loading, ProviderStatus.Loading, ProviderStatus.Loading),
            ("failed", ProviderStatus.Error, ProviderStatus.Error, ProviderStatus.Error),
            ("stale", ProviderStatus.Error, ProviderStatus.Loaded, ProviderStatus.Stale),
        };
        foreach (var language in Enum.GetValues<AppLanguage>())
        {
            foreach (var state in states)
            {
                using var host = new FlyoutTestHost(new AppSettings
                {
                    Theme = theme,
                    Appearance = AppearanceMode.Light,
                    Language = language,
                    GeminiVisible = true,
                    CompanionEnabled = false,
                });
                host.Store.Claude = new ProviderState<ClaudeAccountSnapshot>(state.Claude, Message: failure);
                host.Store.Codex = state.Codex == ProviderStatus.Loaded
                    ? ProviderState<OpenAIUsageData>.Loaded(new OpenAIUsageData("free", null, null, []))
                    : new ProviderState<OpenAIUsageData>(state.Codex, Message: failure);
                host.Store.Gemini = new ProviderState<GeminiUsageData>(
                    state.Gemini,
                    state.Gemini == ProviderStatus.Stale ? host.Store.Gemini.Usage : null,
                    failure);
                host.Show();

                AssertNothingIsCutOff(host);
                AssertDrawn(host, $"state-{theme}-{state.Name}-{language}");
            }
        }
    });

    [Fact]
    public void TheTokenDetailsHaveTheLookOfTheFlyout() => WpfTestHost.Run(() =>
    {
        foreach (var theme in new[] { ThemeKind.Halo, ThemeKind.Daangn })
        {
            foreach (var language in Enum.GetValues<AppLanguage>())
            {
                using var host = new FlyoutTestHost(new AppSettings
                {
                    Theme = theme,
                    Language = language,
                    Appearance = AppearanceMode.Dark,
                }).Show();
                var button = host.Find<TodayTokensButton>("today-token-details-button");
                host.Click(button);

                var details = button?.Popup?.View;
                Assert.NotNull(details);
                Assert.Equal(310, details.ActualWidth);
                Assert.Same(host.Window.FindResource("WindowBackgroundBrush"), details.FindResource("WindowBackgroundBrush"));
                Assert.True(ConnectRendering.Render(details, $"tokens-{theme}-{language}") > 1_000);
            }
        }
    });

    [Fact]
    public void HighContrastShowsEveryPart() => WpfTestHost.Run(() =>
    {
        foreach (var theme in new[] { ThemeKind.Halo, ThemeKind.Daangn })
        {
            using var host = new FlyoutTestHost(
                new AppSettings { Theme = theme, Language = AppLanguage.English, FloatingWidgetVisible = true },
                highContrast: true);
            host.Store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
            host.Show();
            var glyphs = WpfTestHost.Descendants<FlyoutGlyph>(host.Window).Where(glyph => glyph.IsVisible).ToArray();

            Assert.Equal(7, glyphs.Length);
            Assert.All(glyphs, glyph => Assert.NotEqual(
                Assert.IsType<System.Windows.Media.SolidColorBrush>(host.Window.FindResource("WindowBackgroundBrush")).Color,
                Assert.IsType<System.Windows.Media.SolidColorBrush>(glyph.Foreground).Color));
            AssertDrawn(host, $"contrast-{theme}");
        }
    });

    private static void AssertNothingIsCutOff(FlyoutTestHost host)
    {
        var content = host.Window.ProviderSections;
        Assert.Equal(360, host.Window.ActualWidth);
        Assert.InRange(host.Window.ActualHeight, 100, 645);
        Assert.Equal(318, content.ActualWidth);
        Assert.All(
            content.Children.Cast<FrameworkElement>().Where(part => part.IsVisible),
            part => Assert.True(part.DesiredSize.Width <= 318, $"{part} needs {part.DesiredSize.Width}."));
        var footer = WpfTestHost.Descendants<FlyoutFooter>(host.Window).Single();
        var toggle = host.Find<System.Windows.Controls.Button>("flyout-widget-button");
        var tokens = host.Find<System.Windows.Controls.Button>("today-token-details-button");
        Assert.NotNull(toggle);
        Assert.NotNull(tokens);
        Assert.True(
            toggle.TranslatePoint(new Point(toggle.ActualWidth, 0), footer).X <= tokens.TranslatePoint(default, footer).X,
            "The widget button runs into the icons.");
    }

    private static void AssertDrawn(FlyoutTestHost host, string name) =>
        Assert.True(ConnectRendering.Render(host.Named<FrameworkElement>("Panel"), name) > 1_000);
}
