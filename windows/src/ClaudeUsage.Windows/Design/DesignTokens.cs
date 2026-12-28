using System.Windows;
using ClaudeUsage.Windows.Services;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;
using SystemColors = System.Windows.SystemColors;

namespace ClaudeUsage.Windows.Design;

/// <summary>
/// Colours and corner radii of one theme in one appearance, ported from the macOS
/// <c>DesignSystem.swift</c>. <c>ThemeResourceManager</c> publishes the active instance under
/// <see cref="ResourceKey"/> and derives every themed brush from it.
/// </summary>
/// <remarks>
/// The dark level colours are the light ones with OKLCH lightness reduced by 0.06, because the
/// same colour looks brighter on a dark background.
/// </remarks>
public sealed record DesignTokens
{
    public const string ResourceKey = "DesignTokens";

    private const double LinearTrackOpacity = 0.12;
    private const double RingTrackOpacity = 0.15;
    private const double DarkTrackOpacity = 0.18;

    private DesignTokens()
    {
    }

    public ThemeKind Theme { get; private init; }

    public bool IsDark { get; private init; }

    public bool IsHighContrast { get; private init; }

    public MediaColor Accent { get; private init; }

    public MediaColor AccentSecondary { get; private init; }

    /// <summary>Text and symbols on top of <see cref="Accent"/>.</summary>
    public MediaColor AccentForeground { get; private init; }

    public MediaColor Warning { get; private init; }

    public MediaColor Danger { get; private init; }

    /// <summary>Status green. It is not a usage level colour.</summary>
    public MediaColor Success { get; private init; }

    /// <summary>Ring track below 70%.</summary>
    public MediaColor RingTrack { get; private init; }

    /// <summary>Plan badge background, composition bar background and inactive page dots.</summary>
    public MediaColor AccentMuted { get; private init; }

    public MediaColor TextPrimary { get; private init; }

    public MediaColor TextSecondary { get; private init; }

    public MediaColor TextTertiary { get; private init; }

    public MediaColor Background { get; private init; }

    public MediaColor BackgroundSecondary { get; private init; }

    public MediaColor Border { get; private init; }

    public MediaColor Divider { get; private init; }

    /// <summary>The line between sections: macOS draws the system separator over <see cref="Divider"/>.</summary>
    public MediaColor SectionDivider { get; private init; }

    /// <summary>Connection dot beside a provider name in the gauge themes.</summary>
    public MediaColor StatusDot { get; private init; }

    /// <summary>Row labels and the plan caption.</summary>
    public MediaColor GaugeCaption { get; private init; }

    public MediaColor AppIconStart { get; private init; }

    public MediaColor AppIconEnd { get; private init; }

    public double CornerCard { get; private init; }

    public double CornerOuter { get; private init; }

    public double CornerSmall { get; private init; }

    public bool IsLegacy => Theme.IsLegacy();

    /// <summary>Halo and Aura drop the minutes while a weekly limit has a day or more left.</summary>
    public bool UsesShortTimer => Theme is ThemeKind.Halo or ThemeKind.Aura;

    public MediaColor ColorOf(UsageLevel level) => level switch
    {
        UsageLevel.Danger => Danger,
        UsageLevel.Warning => Warning,
        _ => Accent,
    };

    public MediaColor RingTrackOf(UsageLevel level) => level switch
    {
        UsageLevel.Danger => Danger.WithOpacity(RingTrackOpacity),
        UsageLevel.Warning => Warning.WithOpacity(RingTrackOpacity),
        _ => RingTrack,
    };

    public MediaColor LinearTrackOf(UsageLevel level) => ColorOf(level).WithOpacity(LinearTrackOpacity);

    public static DesignTokens Resolve(ThemeKind theme, bool dark)
    {
        var common = Common(theme, dark);
        return theme switch
        {
            ThemeKind.Daangn => Daangn(common),
            ThemeKind.Donut => Donut(common),
            ThemeKind.Toss or ThemeKind.Halo => Blue(common),
            ThemeKind.Hybrid or ThemeKind.Aura => Sky(common),
            _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
        };
    }

    /// <summary>Keeps the theme's geometry and replaces every colour with a Windows system colour.</summary>
    public static DesignTokens ResolveHighContrast(ThemeKind theme, bool dark)
    {
        var window = SystemColors.WindowColor;
        var text = SystemColors.WindowTextColor;
        var highlight = SystemColors.HighlightColor;
        return Resolve(theme, dark) with
        {
            IsHighContrast = true,
            Accent = highlight,
            AccentSecondary = highlight,
            AccentForeground = SystemColors.HighlightTextColor,
            Warning = highlight,
            Danger = highlight,
            Success = highlight,
            RingTrack = window,
            AccentMuted = window,
            TextPrimary = text,
            TextSecondary = text,
            TextTertiary = text,
            Background = window,
            BackgroundSecondary = window,
            Border = text,
            Divider = text,
            SectionDivider = text,
            StatusDot = highlight,
            GaugeCaption = text,
            AppIconStart = highlight,
            AppIconEnd = highlight,
        };
    }

    private static DesignTokens Common(ThemeKind theme, bool dark) => new()
    {
        Theme = theme,
        IsDark = dark,
        AccentForeground = MediaColors.White,
        TextPrimary = (dark ? MediaColors.White : MediaColors.Black).WithOpacity(0.85),
        TextSecondary = ColorHex.Rgb(dark ? 0xC7C7C7u : 0x495056u),
        TextTertiary = ColorHex.Rgb(dark ? 0x8C8C8Cu : 0x868E96u),
        Background = ColorHex.Rgb(dark ? 0x1E1F23u : 0xFFFFFFu),
        BackgroundSecondary = ColorHex.Rgb(dark ? 0x282A2Fu : 0xF9FAFBu),
        Border = dark ? MediaColors.White.WithOpacity(0.10) : MediaColors.Black.WithOpacity(0.06),
        Divider = dark ? MediaColors.White.WithOpacity(0.08) : ColorHex.Rgb(0xF1F3F5),
        SectionDivider = dark ? MediaColors.White.WithOpacity(0.172) : ColorHex.Rgb(0xDEE0E1),
        GaugeCaption = ColorHex.Rgb(dark ? 0x8C8C8Cu : 0x6B7280u),
    };

    private static DesignTokens Daangn(DesignTokens common)
    {
        var accent = ColorHex.Rgb(0xFF6F0F);
        var track = common.IsDark ? accent.WithOpacity(DarkTrackOpacity) : ColorHex.Rgb(0xFFE8D6);
        return WithAccent(common, accent, secondary: 0xFF8F1F, success: 0x51CF66) with
        {
            Warning = ColorHex.Rgb(0xFF9500),
            Danger = ColorHex.Rgb(0xF14452),
            RingTrack = track,
            AccentMuted = track,
            CornerCard = 16,
            CornerOuter = 22,
            CornerSmall = 999,
        };
    }

    private static DesignTokens Donut(DesignTokens common)
    {
        var blue = Blue(common);
        return blue with
        {
            Warning = ColorHex.Rgb(common.IsDark ? 0xE56B0Au : 0xFF7A1Au),
            RingTrack = blue.Accent.WithOpacity(common.IsDark ? DarkTrackOpacity : RingTrackOpacity),
            CornerCard = 16,
            CornerOuter = 22,
            CornerSmall = 999,
        };
    }

    private static DesignTokens Blue(DesignTokens common)
    {
        var accent = ColorHex.Rgb(common.IsDark ? 0x1B6FE1u : 0x3182F6u);
        var track = common.IsDark ? accent.WithOpacity(DarkTrackOpacity) : ColorHex.Rgb(0xE8F2FF);
        return WithAccent(common, accent, secondary: 0x5AA8FF, success: 0x51CF66) with
        {
            Warning = ColorHex.Rgb(common.IsDark ? 0xE48608u : 0xFF9500u),
            Danger = ColorHex.Rgb(common.IsDark ? 0xDB2C41u : 0xF14452u),
            RingTrack = track,
            AccentMuted = track,
            CornerCard = 12,
            CornerOuter = 16,
            CornerSmall = 6,
        };
    }

    private static DesignTokens Sky(DesignTokens common)
    {
        var accent = ColorHex.Rgb(common.IsDark ? 0x0B92CEu : 0x0EA5E9u);
        var track = common.IsDark ? accent.WithOpacity(DarkTrackOpacity) : ColorHex.Rgb(0xE2F2FD);
        return WithAccent(common, accent, secondary: 0x06B6D4, success: 0x34D399) with
        {
            Warning = ColorHex.Rgb(common.IsDark ? 0xE16411u : 0xFB731Fu),
            Danger = ColorHex.Rgb(common.IsDark ? 0xE1294Fu : 0xF43F5Eu),
            RingTrack = track,
            AccentMuted = track,
            AppIconStart = ColorHex.Rgb(common.IsDark ? 0x454D61u : 0x0F1729u),
            AppIconEnd = ColorHex.Rgb(common.IsDark ? 0x616B80u : 0x1E293Bu),
            CornerCard = 14,
            CornerOuter = 18,
            CornerSmall = 6,
        };
    }

    private static DesignTokens WithAccent(
        DesignTokens common,
        MediaColor accent,
        uint secondary,
        uint success)
    {
        var secondaryColor = ColorHex.Rgb(secondary);
        var successColor = ColorHex.Rgb(success);
        return common with
        {
            Accent = accent,
            AccentSecondary = secondaryColor,
            Success = successColor,
            StatusDot = common.IsDark ? successColor : ColorHex.Rgb(0x2F9E44),
            AppIconStart = accent,
            AppIconEnd = secondaryColor,
        };
    }
}
