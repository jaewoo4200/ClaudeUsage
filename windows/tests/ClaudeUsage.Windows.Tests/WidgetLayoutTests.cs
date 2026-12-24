using System.Windows;
using System.Windows.Automation;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using ClaudeUsage.Windows.Views.Widgets;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Sizes and places of the macOS widgets. The heights are those of macOS 1.8.2 for three Claude,
/// two Codex and two Gemini rows; fonts of another system may change them by two units.
/// </summary>
public sealed class WidgetLayoutTests
{
    private const double Tolerance = 2;
    private const UsageProvider Claude = UsageProvider.Claude;
    private const UsageProvider Codex = UsageProvider.Codex;
    private const UsageProvider Gemini = UsageProvider.Gemini;

    // The samples contain reset passes, which adds a fifth row beside the companion.
    private const double ResetPassRow = 21;

    public static TheoryData<ThemeKind, double, double, double, double, double, double> Heights => new()
    {
        //  theme            two    open   three  paged  single single, Codex
        { ThemeKind.Daangn, 501, 572, 652, 382, 350, 253 },
        { ThemeKind.Toss, 542, 613, 707, 407, 377, 269 },
        { ThemeKind.Hybrid, 547, 618, 715, 410, 379, 271 },
        { ThemeKind.Donut, 478, 549, 617, 367, 338, 245 },
        { ThemeKind.Halo, 478, 549, 617, 367, 338, 245 },
        { ThemeKind.Aura, 478, 549, 617, 367, 338, 245 },
    };

    [Theory]
    [MemberData(nameof(Heights))]
    public void NarrowLayoutsAreAsHighAsOnMacOS(
        ThemeKind theme, double two, double open, double three, double paged, double single, double codex) =>
        WpfTestHost.Run(() =>
        {
            AssertSize(240, two, WidgetLayoutMode.Stacked, theme, Claude, Codex);
            AssertSize(240, open, WidgetLayoutMode.Stacked, theme, isOpen: true, Claude, Codex);
            AssertSize(240, three, WidgetLayoutMode.Stacked, theme, Claude, Codex, Gemini);
            AssertSize(240, paged, WidgetLayoutMode.Paged, theme, Claude, Codex);
            AssertSize(240, single, WidgetLayoutMode.Stacked, theme, Claude);
            AssertSize(240, codex, WidgetLayoutMode.Stacked, theme, Codex);
        });

    [Theory]
    [InlineData(ThemeKind.Daangn, 323, 379, 281, 379)]
    [InlineData(ThemeKind.Toss, 348, 395, 306, 393)]
    [InlineData(ThemeKind.Hybrid, 351, 397, 309, 396)]
    [InlineData(ThemeKind.Donut, 308, 371, 266, 368)]
    [InlineData(ThemeKind.Halo, 308, 371, 266, 368)]
    [InlineData(ThemeKind.Aura, 308, 371, 266, 368)]
    public void HorizontalIsAsHighAsOnMacOS(
        ThemeKind theme, double two, double open, double withoutCompanion, double openThree) => WpfTestHost.Run(() =>
        {
            const WidgetLayoutMode layout = WidgetLayoutMode.Horizontal;
            AssertSize(480, two + ResetPassRow, layout, theme, Claude, Codex);
            AssertSize(480, open + ResetPassRow, layout, theme, isOpen: true, Claude, Codex);
            AssertSize(716, two + ResetPassRow, layout, theme, Claude, Codex, Gemini);
            AssertSize(716, openThree + ResetPassRow, layout, theme, isOpen: true, Claude, Codex, Gemini);

            var settings = WidgetViewFixture.CreateSettings(layout, theme, providers: [Claude, Codex]);
            settings.CompanionEnabled = false;
            using var fixture = new WidgetViewFixture(settings);
            AssertSize(fixture, 480, withoutCompanion + ResetPassRow);
        });

    [Fact]
    public void OneServiceIsNarrowInEveryLayout() => WpfTestHost.Run(() =>
    {
        foreach (var layout in Enum.GetValues<WidgetLayoutMode>())
        {
            using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(layout, providers: [Codex]));

            AssertSize(fixture, 240, 253);
            Assert.Null(fixture.FindById("widget-previous"));
        }
    });

    [Fact]
    public void TheHorizontalWidgetGrowsAndShrinksWithTheThirdService() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal, providers: [Claude, Codex]));
        List<double> widths = [fixture.Layout.ActualWidth];

        fixture.Settings.GeminiVisible = true;
        fixture.Host.Settle();
        widths.Add(fixture.Layout.ActualWidth);
        fixture.Settings.GeminiVisible = false;
        fixture.Host.Settle();
        widths.Add(fixture.Layout.ActualWidth);

        Assert.Equal([480, 716, 480], widths);
    });

    [Fact]
    public void LayoutAndThemeChangesLeadBackToTheSameSize() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture();
        var original = fixture.Layout.RenderSize;

        foreach (var theme in new[] { ThemeKind.Halo, ThemeKind.Toss, ThemeKind.Daangn })
        {
            fixture.Settings.Theme = theme;
            fixture.Host.ApplyTheme(fixture.Settings);
            foreach (var layout in new[] { WidgetLayoutMode.Horizontal, WidgetLayoutMode.Paged, WidgetLayoutMode.Stacked })
            {
                fixture.Settings.WidgetLayout = layout;
                fixture.Host.Settle();
                Assert.Equal(layout == WidgetLayoutMode.Horizontal ? 480 : 240, fixture.Layout.ActualWidth);
                Assert.True(fixture.Layout.ActualHeight > 180);
            }
        }

        Assert.Equal(original, fixture.Layout.RenderSize);
    });

    [Theory]
    [InlineData(320, 2000)]
    [InlineData(400, 2000)]
    [InlineData(479, 2000)]
    [InlineData(480, 2000)]
    [InlineData(600, 2000)]
    [InlineData(2000, 200)]
    public void ASmallMonitorMakesTheWholeCardSmaller(double width, double height) => WpfTestHost.Run(() =>
    {
        using var surface = new SurfaceFixture(WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal));
        using var view = new WidgetView(surface.Context, WidgetPanelKind.Combined);
        var content = new WidgetContentHost { Limit = new Size(width, height), Child = view };
        using var host = new WpfTestHost(surface.Settings, content);
        host.Show();

        var card = view.CurrentLayout.RenderSize;
        var scale = Math.Min(1, Math.Min(width / card.Width, height / card.Height));

        Assert.Equal(480, card.Width);
        Assert.Equal(480 * scale, content.ContentSize.Width, precision: 1);
        Assert.Equal(card.Height * scale, content.ContentSize.Height, precision: 1);
    });

    [Fact]
    public void GeminiKeepsItsHeightWhileItReconnects() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(providers: [Gemini]), WidgetPanelKind.Combined);
        var usage = fixture.Store.Gemini.Usage;
        var heights = new List<double>();

        foreach (var status in new[] { ProviderStatus.Loaded, ProviderStatus.Reconnecting, ProviderStatus.Stale })
        {
            fixture.Store.Gemini = new ProviderState<GeminiUsageData>(status, usage);
            fixture.Store.NotifyChanged();
            fixture.Host.Settle();
            heights.Add(fixture.Layout.ActualHeight);
        }

        Assert.Single(heights.Distinct());
    });

    [Theory]
    [InlineData(WidgetLayoutMode.Stacked, new[] { "Claude", "Codex", "Gemini" })]
    [InlineData(WidgetLayoutMode.Horizontal, new[] { "Claude", "Codex", "Gemini" })]
    [InlineData(WidgetLayoutMode.Paged, new[] { "Claude" })]
    public void ServicesStandInTheOrderOfMacOS(WidgetLayoutMode layout, string[] expected) => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(layout, providers: [Gemini, Codex, Claude]));

        var origins = fixture.Sections.Select(section => section.TranslatePoint(default, fixture.Layout)).ToArray();

        Assert.Equal(expected, fixture.Sections.Select(section => section.Provider.ToString()));
        Assert.Equal(origins.OrderBy(origin => origin.X).ThenBy(origin => origin.Y), origins);
    });

    [Fact]
    public void HorizontalColumnsAreEquallyWideAndTheMixStandsUnderTheSecondService() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal, providers: [Claude, Codex, Gemini]));

        var sections = fixture.Sections.ToArray();
        var mix = Assert.IsAssignableFrom<FrameworkElement>(fixture.FindById("widget-breakdown"));

        Assert.All(sections, section => Assert.InRange(section.ActualWidth, 211, 212));
        var codex = sections[1].TranslatePoint(new Point(0, sections[1].ActualHeight), fixture.Layout);
        var place = mix.TranslatePoint(default, fixture.Layout);
        Assert.Equal(codex.X, place.X, precision: 1);
        Assert.True(place.Y > codex.Y);
    });

    [Fact]
    public void TheLinesOfTheUpperAndLowerHalfMeet() => WpfTestHost.Run(() =>
    {
        using var fixture = new WidgetViewFixture(
            WidgetViewFixture.CreateSettings(WidgetLayoutMode.Horizontal, providers: [Claude, Codex]));

        var lines = fixture.Find<System.Windows.Controls.Border>()
            .Where(border => border is { ActualWidth: 1, ActualHeight: > 20 })
            .Select(line => line.TranslatePoint(default, fixture.Layout).X)
            .ToArray();

        Assert.Equal(2, lines.Length);
        Assert.Equal(lines[0], lines[1]);
        Assert.Equal(240, lines[0], tolerance: 1);
    });

    [Theory]
    [CombinatorialLayouts]
    public void EveryWidgetHasExactlyOneHideButton(ThemeKind theme, WidgetLayoutMode layout) => WpfTestHost.Run(() =>
    {
        var settings = WidgetViewFixture.CreateSettings(layout, theme);
        settings.CompanionEnabled = false;
        WidgetPanelKind[] kinds = layout == WidgetLayoutMode.Separate
            ? [WidgetPanelKind.Claude, WidgetPanelKind.Codex]
            : [WidgetPanelKind.Combined];
        foreach (var kind in kinds)
        {
            using var fixture = new WidgetViewFixture(settings, kind, hasReadings: false);
            fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
            fixture.Store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
            fixture.Store.NotifyChanged();
            fixture.Host.Settle();

            var button = Assert.Single(
                fixture.Find<Button>(),
                candidate => AutomationProperties.GetAutomationId(candidate) == "widget-hide");
            Assert.True(button.IsVisible);
            Assert.Equal(new Size(22, 22), button.RenderSize);
            Assert.Equal(L10n.T("widget_hide_this", AppLanguage.English), button.ToolTip);
            Assert.Equal(button.ToolTip, AutomationProperties.GetName(button));
            var center = button.TranslatePoint(new Point(11, 11), fixture.Layout);
            Assert.InRange(center.X, fixture.Layout.ActualWidth - 36, fixture.Layout.ActualWidth - 20);
            Assert.InRange(center.Y, 20, 36);

            fixture.Click("widget-hide");

            Assert.Equal([kind], fixture.Surface.Actions.HiddenWidgets);
        }
    });

    [Fact]
    public void NothingIsWiderThanTheCardInAnyThemeAndLanguage() => WpfTestHost.Run(() =>
    {
        foreach (var theme in Enum.GetValues<ThemeKind>())
        {
            foreach (var language in Enum.GetValues<AppLanguage>())
            {
                using var fixture = new WidgetViewFixture(WidgetViewFixture.CreateSettings(
                    WidgetLayoutMode.Horizontal, theme, language, Claude, Codex, Gemini));
                foreach (var section in fixture.Sections)
                {
                    Assert.True(
                        section.DesiredSize.Width <= section.ActualWidth + 0.5,
                        $"{theme} {language}: {section.DesiredSize.Width} in {section.ActualWidth}");
                }
            }
        }
    });

    private static void AssertSize(
        double width, double height, WidgetLayoutMode layout, ThemeKind theme, params UsageProvider[] providers) =>
        AssertSize(width, height, layout, theme, isOpen: false, providers);

    private static void AssertSize(
        double width,
        double height,
        WidgetLayoutMode layout,
        ThemeKind theme,
        bool isOpen,
        params UsageProvider[] providers)
    {
        foreach (var language in Enum.GetValues<AppLanguage>())
        {
            var settings = WidgetViewFixture.CreateSettings(layout, theme, language, providers);
            settings.WidgetBreakdownPinned = isOpen;
            using var fixture = new WidgetViewFixture(settings);
            AssertSize(fixture, width, height);
        }
    }

    private static void AssertSize(WidgetViewFixture fixture, double width, double height)
    {
        var settings = fixture.Settings;
        var actual = fixture.Layout.RenderSize;
        Assert.True(
            Math.Abs(actual.Width - width) < 0.01 && Math.Abs(actual.Height - height) <= Tolerance,
            $"{settings.Theme} {settings.WidgetLayout} {settings.Language}: {actual} instead of {width},{height}");
    }

    /// <summary>All six themes in all four layouts.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    private sealed class CombinatorialLayoutsAttribute : Xunit.Sdk.DataAttribute
    {
        public override IEnumerable<object[]> GetData(System.Reflection.MethodInfo testMethod) =>
            from theme in Enum.GetValues<ThemeKind>()
            from layout in Enum.GetValues<WidgetLayoutMode>()
            select new object[] { theme, layout };
    }
}
