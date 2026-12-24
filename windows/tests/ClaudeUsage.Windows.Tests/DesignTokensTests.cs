using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class DesignTokensTests
{
    private const double Tolerance = 1e-9;

    public static TheoryData<ThemeKind> Themes => [.. Enum.GetValues<ThemeKind>()];

    [Fact]
    public void OriginalAndGaugeThemesAreDisjointAndComplete()
    {
        var legacy = Enum.GetValues<ThemeKind>().Where(theme => DesignTokens.Resolve(theme, dark: false).IsLegacy);
        var gauges = Enum.GetValues<ThemeKind>().Where(theme => !DesignTokens.Resolve(theme, dark: false).IsLegacy);

        Assert.Equal([ThemeKind.Daangn, ThemeKind.Toss, ThemeKind.Hybrid], legacy);
        Assert.Equal([ThemeKind.Donut, ThemeKind.Halo, ThemeKind.Aura], gauges);
    }

    [Fact]
    public void DaangnKeepsItsOrangeInBothAppearances()
    {
        var orange = Color.FromRgb(255, 111, 15);

        Assert.Equal(orange, DesignTokens.Resolve(ThemeKind.Daangn, dark: false).Accent);
        Assert.Equal(orange, DesignTokens.Resolve(ThemeKind.Daangn, dark: true).Accent);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void DarkAccentsAreTheirOwnColoursInEveryThemeButDaangn(ThemeKind theme)
    {
        var light = DesignTokens.Resolve(theme, dark: false);
        var dark = DesignTokens.Resolve(theme, dark: true);

        Assert.Equal(theme == ThemeKind.Daangn, light.Accent == dark.Accent);
        Assert.NotEqual(light.Background, dark.Background);
        Assert.NotEqual(light.TextPrimary, dark.TextPrimary);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void EveryAppearanceAndLanguageLoadsWithTokensAndBrushesThatAgree(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        foreach (var appearance in new[] { AppearanceMode.Light, AppearanceMode.Dark })
        {
            foreach (var language in new[] { AppLanguage.Korean, AppLanguage.English })
            {
                var resources = new ResourceDictionary();
                var settings = new AppSettings { Theme = theme, Appearance = appearance, Language = language };

                ThemeResourceManager.ApplyResources(resources, settings, highContrast: false);

                var tokens = Assert.IsType<DesignTokens>(resources[DesignTokens.ResourceKey]);
                Assert.Equal((theme, appearance == AppearanceMode.Dark), (tokens.Theme, tokens.IsDark));
                Assert.Equal(tokens.Accent, Brush(resources, "AccentBrush"));
                Assert.Equal(tokens.TextPrimary, Brush(resources, "PrimaryTextBrush"));
                Assert.Equal(tokens.BackgroundSecondary, Brush(resources, "SecondarySurfaceBrush"));
                Assert.Equal(tokens.GaugeCaption, Brush(resources, "GaugeCaptionBrush"));
                Assert.Equal(tokens.StatusDot, Brush(resources, "StatusDotBrush"));
            }
        }
    });

    [Theory]
    [MemberData(nameof(Themes))]
    public void HighContrastTokensUseOnlySystemColours(ThemeKind theme) => WpfTestHost.Run(() =>
    {
        var resources = new ResourceDictionary();
        var settings = new AppSettings { Theme = theme, Appearance = AppearanceMode.Dark };

        ThemeResourceManager.ApplyResources(resources, settings, highContrast: true);

        var tokens = Assert.IsType<DesignTokens>(resources[DesignTokens.ResourceKey]);
        Assert.True(tokens.IsHighContrast);
        Assert.Equal(theme, tokens.Theme);
        Assert.Equal(SystemColors.HighlightColor, tokens.ColorOf(UsageLevel.Danger));
        Assert.Equal(SystemColors.WindowTextColor, tokens.TextTertiary);
        Assert.Equal(SystemColors.WindowColor, tokens.Background);
    });

    [Theory]
    [InlineData(69.99, UsageLevel.Ok)]
    [InlineData(70, UsageLevel.Warning)]
    [InlineData(89.99, UsageLevel.Warning)]
    [InlineData(90, UsageLevel.Danger)]
    public void LevelsChangeAt70And90(double utilization, UsageLevel expected) =>
        Assert.Equal(expected, UsageLevels.Of(utilization));

    [Fact]
    public void SpectrumRunsFromBlueThroughOrangeToRed()
    {
        Assert.Equal(41, GaugePalette.DonutLight.Count);
        Assert.Equal(41, GaugePalette.DonutDark.Count);
        Assert.Equal(0x3182F6u, GaugePalette.DonutLight[0]);
        Assert.Equal(0x3182F6u, GaugePalette.DonutLight[16]);
        Assert.Equal(0xFF7A1Au, GaugePalette.DonutLight[28]);
        Assert.Equal(0xFF7A1Au, GaugePalette.DonutLight[32]);
        Assert.Equal(0xF14452u, GaugePalette.DonutLight[36]);
    }

    [Theory]
    [InlineData(89, 0)]
    [InlineData(90, 0)]
    [InlineData(92.5, 0.5)]
    [InlineData(95, 1)]
    [InlineData(100, 1)]
    public void DonutTurnsRedBetween90And95(double utilization, double expected) =>
        Assert.Equal(expected, GaugePalette.DonutRedBlend(utilization), Tolerance);

    [Fact]
    public void FullBlendMakesEveryStopRedAndNoBlendKeepsThem()
    {
        const uint Red = 0xF14452;

        Assert.All(GaugePalette.DonutLight, stop =>
        {
            Assert.Equal(Red, GaugePalette.MixHex(stop, Red, 1));
            Assert.Equal(stop, GaugePalette.MixHex(stop, Red, 0));
        });
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void ThemeNamesSurviveSavingAndLoading(ThemeKind theme)
    {
        var json = JsonSerializer.Serialize(new AppSettings { Theme = theme });

        Assert.Equal(theme, JsonSerializer.Deserialize<AppSettings>(json)!.Theme);
    }

    private static Color Brush(ResourceDictionary resources, string key) =>
        Assert.IsType<SolidColorBrush>(resources[key]).Color;
}
