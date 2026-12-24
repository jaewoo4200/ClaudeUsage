using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class GaugeRenderingTests
{
    [Theory]
    [InlineData(ThemeKind.Toss)]
    [InlineData(ThemeKind.Hybrid)]
    [InlineData(ThemeKind.Halo)]
    public void BarsAreFilledExactlyAsFarAsTheLimitIsUsed(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        GaugeElement gauge = theme == ThemeKind.Halo ? new HaloBar() : new UsageBar();
        var pixels = Render(gauge, theme, new GaugeReading(50), 200, 24, out var width);
        var row = pixels.Skip(12 * width).Take(width).ToArray();

        // The colour jumps at the middle only; next to it the gradient and the glow change slowly.
        var jump = Distance(row[97], row[103]);
        var slope = Math.Max(Distance(row[91], row[97]), Distance(row[103], row[109]));
        Assert.True(jump > 200 && jump > 3 * slope, $"jump {jump}, slope {slope}");
    });

    [Fact]
    public void DonutIsFilledClockwiseFromTheTop() => WpfTestHost.Run(() =>
    {
        var pixels = Render(new DonutGauge(), ThemeKind.Donut, new GaugeReading(25), 100, 100, out var width);
        var blue = DesignTokens.Resolve(ThemeKind.Donut, dark: false).Accent;

        // Middle of the ring at 1:30 and at 10:30.
        Assert.True(Distance(pixels[(22 * width) + 78], blue) < 30);
        Assert.True(Distance(pixels[(22 * width) + 22], blue) > 100);
        // Only a trace of the glow reaches the middle of the hole.
        Assert.InRange(pixels[(50 * width) + 50].A, 0, 8);
    });

    [Fact]
    public void UtilizationAboveTheLimitFillsTheGaugeButKeepsItsNumber() => WpfTestHost.Run(() =>
    {
        var reading = new GaugeReading(130);

        Assert.Equal(1, reading.Fraction);
        Assert.Equal(UsageLevel.Danger, reading.Level);
        Assert.Equal("130%", Name(new UsageBar { Reading = reading }));
        Assert.Equal(0, new GaugeReading(-5).Fraction);
    });

    [Theory]
    [InlineData(ThemeKind.Donut)]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Aura)]
    public void GlowLeavesTheElementNormallyAndIsOffInHighContrast(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        Assert.True(PaintsOutside(theme, highContrast: false));
        Assert.False(PaintsOutside(theme, highContrast: true));
    });

    [Theory]
    [InlineData(ThemeKind.Daangn)]
    [InlineData(ThemeKind.Toss)]
    [InlineData(ThemeKind.Hybrid)]
    [InlineData(ThemeKind.Donut)]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Aura)]
    public void ThemePreviewKeepsItsOwnColoursInsideAnotherTheme(ThemeKind previewed) => WpfTestHost.Run(() =>
    {
        var preview = new SettingsThemePreview { Theme = previewed };
        var app = previewed == ThemeKind.Daangn ? ThemeKind.Toss : ThemeKind.Daangn;
        using var host = Host(preview, app, highContrast: false);
        host.Show();
        var before = WpfTestHost.Pixels(preview, out _);

        Assert.Equal((88, 40), (preview.ActualWidth, preview.ActualHeight));
        Assert.Equal(previewed, DesignScope.GetTokens(preview.Child).Theme);

        host.ApplyTheme(new AppSettings { Theme = previewed, Appearance = AppearanceMode.Light });
        Assert.Equal(before, WpfTestHost.Pixels(preview, out _));

        preview.SampleScale = 1;
        host.Settle();
        Assert.Equal(56, preview.ActualWidth);
    });

    private static bool PaintsOutside(ThemeKind theme, bool highContrast)
    {
        const int Room = 30;
        GaugeElement gauge = theme switch
        {
            ThemeKind.Donut => new DonutGauge { Width = 60 },
            ThemeKind.Halo => new HaloBar(),
            _ => new AuraGauge(),
        };
        gauge.Reading = new GaugeReading(40, "2:30:00");
        gauge.Margin = new Thickness(Room);
        gauge.Height = 60;
        var frame = new Border { Child = gauge, Width = 260, Height = 60 + (2 * Room) };
        using var host = Host(frame, theme, highContrast);
        DesignScope.FollowAppTheme(frame);
        host.Show();
        var pixels = WpfTestHost.Pixels(frame, out var width);
        return pixels.Take((Room - 2) * width).Any(pixel => pixel.A > 8);
    }

    private static Color[] Render(
        GaugeElement gauge,
        ThemeKind theme,
        GaugeReading reading,
        double width,
        double height,
        out int pixelWidth)
    {
        gauge.Reading = reading;
        gauge.Width = width;
        gauge.Height = height;
        DesignScope.SetTokens(gauge, DesignTokens.Resolve(theme, dark: false));
        using var host = Host(gauge, theme, highContrast: false);
        host.Show();
        return WpfTestHost.Pixels(gauge, out pixelWidth);
    }

    private static WpfTestHost Host(UIElement content, ThemeKind theme, bool highContrast) => new(
        new AppSettings { Theme = theme, Appearance = AppearanceMode.Light, Language = AppLanguage.English },
        content,
        highContrast);

    private static string Name(UIElement element) =>
        System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(element).GetName();

    // Colours are premultiplied, so a transparent pixel is far from every opaque one.
    private static int Distance(Color a, Color b) =>
        Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) + Math.Abs(a.A - b.A);
}
