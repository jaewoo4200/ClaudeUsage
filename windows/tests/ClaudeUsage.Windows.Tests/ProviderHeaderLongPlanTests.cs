using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Some business plans have names that are as long as the header.</summary>
public sealed class ProviderHeaderLongPlanTests
{
    private const double FlyoutWidth = 318;

    /// <summary>A column of the horizontal widget with the button that hides the widget.</summary>
    private const double NarrowestWidgetWidth = 180;

    public static TheoryData<ThemeKind, MetricDensity, AppLanguage> Headers()
    {
        var data = new TheoryData<ThemeKind, MetricDensity, AppLanguage>();
        foreach (var theme in Enum.GetValues<ThemeKind>())
        {
            data.Add(theme, MetricDensity.Regular, AppLanguage.English);
            data.Add(theme, MetricDensity.Regular, AppLanguage.Korean);
            data.Add(theme, MetricDensity.Compact, AppLanguage.English);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Headers))]
    public void NothingIsCutAndNothingOverlaps(
        ThemeKind theme,
        MetricDensity density,
        AppLanguage language) => WpfTestHost.Run(() =>
    {
        using var store = Store(theme, language);
        using var header = new ProviderHeader(store, UsageProvider.Codex, density)
        {
            Width = density == MetricDensity.Regular ? FlyoutWidth : NarrowestWidgetWidth,
        };
        using var host = new WpfTestHost(store.Settings, header);
        host.Show();

        Assert.All(
            WpfTestHost.Descendants<FrameworkElement>(header),
            element => Assert.True(LayoutInformation.GetLayoutClip(element) is null, $"{element} is cut."));
        var texts = WpfTestHost.Descendants<FrameworkElement>(header)
            .Where(element => element is TextBlock or GaugeTextElement or TrackedText or Ellipse)
            .Select(element => new Rect(element.TranslatePoint(default, header), element.RenderSize))
            .ToArray();
        Assert.All(texts, (text, index) => Assert.All(
            texts.Skip(index + 1),
            other => Assert.False(Overlap(text, other), $"{text} and {other} overlap.")));
    });

    [Theory]
    [InlineData(AppLanguage.English)]
    [InlineData(AppLanguage.Korean)]
    public void AWideHeaderShowsTheWholePlanBesideTheWrappedStatus(AppLanguage language) => WpfTestHost.Run(() =>
    {
        using var store = Store(ThemeKind.Toss, language);
        using var header = new ProviderHeader(store, UsageProvider.Codex, MetricDensity.Regular) { Width = FlyoutWidth };
        using var host = new WpfTestHost(store.Settings, header);
        host.Show();

        var plan = Assert.Single(WpfTestHost.Descendants<TextBlock>(Assert.Single(
            WpfTestHost.Descendants<PlanBadge>(header))));
        var status = Assert.Single(
            WpfTestHost.Descendants<TextBlock>(header),
            text => AutomationProperties.GetName(text) == L10n.T("connected_automatically", language));

        Assert.Equal("Enterprise Cbp Usage Based", plan.Text);
        Assert.Equal(UiText.LineHeight(plan.FontSize), plan.ActualHeight);
        Assert.True(status.ActualHeight <= 2 * UiText.LineHeight(status.FontSize), "The status needs too many lines.");
    });

    [Fact]
    public void APlanInOneLineEndsInsideItsRoom() => WpfTestHost.Run(() =>
    {
        const int room = 60;

        var (_, right) = Ink(new TrackedText("ENTERPRISE CBP USAGE BASED", 9, 0.72, Colors.Black), room);

        Assert.InRange(right, room / 2, room);
    });

    [Theory]
    [InlineData(90)]
    [InlineData(30)]
    public void AWrappedPlanLosesNoLetter(int room) => WpfTestHost.Run(() =>
    {
        const string plan = "Enterprise Cbp Usage Based";
        var (whole, _) = Ink(new TrackedText(plan, 10, 0.5, Colors.Black), room: 239);

        var (wrapped, right) = Ink(new TrackedText(plan, 10, 0.5, Colors.Black) { Wraps = true }, room);

        Assert.InRange(right, room / 2, room);
        Assert.InRange(wrapped / whole, 0.95, 1.05);
    });

    [Fact]
    public void TheHybridWidgetWrapsALongPlan() => WpfTestHost.Run(() =>
    {
        using var store = Store(ThemeKind.Hybrid, AppLanguage.English);
        using var header = new ProviderHeader(store, UsageProvider.Codex, MetricDensity.Compact)
        {
            Width = NarrowestWidgetWidth,
        };
        using var host = new WpfTestHost(store.Settings, header);
        host.Show();
        _ = ConnectRendering.Render(header, "plan-hybrid-compact");

        var plan = Assert.Single(WpfTestHost.Descendants<TrackedText>(header));

        Assert.True(plan.ActualHeight >= 2 * UiText.LineHeight(10), "The plan stays in one line.");
    });

    /// <summary>How much ink the text has, and where it ends on the right.</summary>
    private static (double Amount, int Right) Ink(TrackedText text, int room)
    {
        text.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        var row = new Grid
        {
            Width = 240,
            Background = System.Windows.Media.Brushes.White,
            ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(room) }, new ColumnDefinition() },
            Children = { text },
        };
        using var host = new WpfTestHost(new AppSettings(), row);
        host.Show();
        var inked = WpfTestHost.Pixels(row, out var width)
            .Select((color, index) => (Amount: 1 - (color.G / 255d), X: index % width))
            .Where(pixel => pixel.Amount > 0)
            .ToArray();

        Assert.NotEmpty(inked);
        return (inked.Sum(pixel => pixel.Amount), inked.Max(pixel => pixel.X));
    }

    private static bool Overlap(Rect first, Rect second)
    {
        first.Intersect(second);
        return !first.IsEmpty && first is { Width: > 0.5, Height: > 0.5 };
    }

    private static UsageStore Store(ThemeKind theme, AppLanguage language)
    {
        var settings = new AppSettings { Theme = theme, Appearance = AppearanceMode.Light, Language = language };
        var codex = UsageSamples.Codex();
        return new UsageStore(settings, new ManualTimeProvider(UsageSamples.Now))
        {
            Codex = ProviderState<OpenAIUsageData>.Loaded(new OpenAIUsageData(
                "enterprise_cbp_usage_based",
                codex.RateLimit,
                codeReviewRateLimit: null,
                additionalRateLimits: [],
                tokenActivity: null,
                rateLimitResetCredits: null)),
        };
    }
}
