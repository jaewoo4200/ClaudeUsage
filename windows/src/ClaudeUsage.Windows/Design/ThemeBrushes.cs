using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;
using WpfPoint = System.Windows.Point;

namespace ClaudeUsage.Windows.Design;

/// <summary>Publishes <see cref="DesignTokens"/> as the resource keys used in XAML.</summary>
internal static class ThemeBrushes
{
    private const double GradientEndOpacity = 0.85;

    public static void AddTo(ResourceDictionary target, DesignTokens tokens)
    {
        target[DesignTokens.ResourceKey] = tokens;
        AddSurfaces(target, tokens);
        AddText(target, tokens);
        AddLevels(target, tokens);
        AddBrand(target, tokens);
        target["WidgetOuterCornerRadius"] = new CornerRadius(tokens.CornerOuter);
        target["WidgetInnerCornerRadius"] = new CornerRadius(tokens.CornerCard);
    }

    private static void AddSurfaces(ResourceDictionary target, DesignTokens tokens)
    {
        target["WindowBackgroundBrush"] = tokens.Background.ToBrush();
        target["SurfaceBrush"] = tokens.Background.ToBrush();
        target["SecondarySurfaceBrush"] = tokens.BackgroundSecondary.ToBrush();
        target["WidgetSecondarySurfaceBrush"] = tokens.BackgroundSecondary.ToBrush();
        target["MetricCardBackgroundBrush"] = tokens.BackgroundSecondary.ToBrush();
        target["WidgetPanelBackgroundBrush"] = tokens.Theme is ThemeKind.Hybrid or ThemeKind.Aura
            ? Gradient(tokens.Background, tokens.BackgroundSecondary, new WpfPoint(0, 1))
            : tokens.Background.ToBrush();
        target["BorderBrush"] = tokens.Border.ToBrush();
        target["DividerBrush"] = tokens.Divider.ToBrush();
        target["SectionDividerBrush"] = tokens.SectionDivider.ToBrush();
    }

    private static void AddText(ResourceDictionary target, DesignTokens tokens)
    {
        target["PrimaryTextBrush"] = tokens.TextPrimary.ToBrush();
        target["SecondaryTextBrush"] = tokens.TextSecondary.ToBrush();
        target["TertiaryTextBrush"] = tokens.TextTertiary.ToBrush();
        target["GaugeCaptionBrush"] = tokens.GaugeCaption.ToBrush();
        target["InverseTextBrush"] = (tokens.IsDark ? tokens.Background : MediaColors.White).ToBrush();
    }

    private static void AddLevels(ResourceDictionary target, DesignTokens tokens)
    {
        // Rings use a slightly stronger track than bars.
        var usesRing = tokens.Theme is ThemeKind.Daangn or ThemeKind.Donut;
        target["AccentBrush"] = tokens.Accent.ToBrush();
        target["AccentSecondaryBrush"] = tokens.AccentSecondary.ToBrush();
        target["AccentMutedBrush"] = tokens.AccentMuted.ToBrush();
        target["WarningBrush"] = tokens.Warning.ToBrush();
        target["DangerBrush"] = tokens.Danger.ToBrush();
        target["SuccessBrush"] = tokens.Success.ToBrush();
        target["StatusDotBrush"] = tokens.StatusDot.ToBrush();
        target["RingTrackBrush"] = tokens.RingTrack.ToBrush();
        target["MetricTrackBrush"] = tokens.LinearTrackOf(UsageLevel.Ok).ToBrush();
        target["WarningTrackBrush"] = Track(UsageLevel.Warning).ToBrush();
        target["DangerTrackBrush"] = Track(UsageLevel.Danger).ToBrush();
        target["AccentGradientBrush"] = LevelGradient(tokens.Accent);
        target["WarningGradientBrush"] = LevelGradient(tokens.Warning);
        target["DangerGradientBrush"] = LevelGradient(tokens.Danger);

        MediaColor Track(UsageLevel level) =>
            usesRing ? tokens.RingTrackOf(level) : tokens.LinearTrackOf(level);
    }

    private static void AddBrand(ResourceDictionary target, DesignTokens tokens)
    {
        target["AppIconGradientBrush"] = Gradient(tokens.AppIconStart, tokens.AppIconEnd, new WpfPoint(1, 1));
        target["ClaudeProviderBrush"] = tokens.Accent.ToBrush();
        target["CodexProviderBrush"] = tokens.TextPrimary.ToBrush();
        target["ClaudeNameBrush"] = GaugePalette.ProviderName(UsageProvider.Claude, tokens.IsDark).ToBrush();
        target["CodexNameBrush"] = GaugePalette.ProviderName(UsageProvider.Codex, tokens.IsDark).ToBrush();
        target["GeminiNameBrush"] = GaugePalette.ProviderName(UsageProvider.Gemini, tokens.IsDark).ToBrush();
    }

    /// <summary>The fill of a hybrid bar, from the level colour to 85% of it.</summary>
    internal static LinearGradientBrush LevelGradient(MediaColor color) =>
        Gradient(color, color.WithOpacity(GradientEndOpacity), new WpfPoint(1, 0));

    private static LinearGradientBrush Gradient(MediaColor from, MediaColor to, WpfPoint end)
    {
        var brush = new LinearGradientBrush(from, to, new WpfPoint(0, 0), end);
        brush.Freeze();
        return brush;
    }
}
