using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Design;

/// <summary>Deep to bright is the fill gradient; ink is the text on top of the background.</summary>
public readonly record struct GaugeLevelColors(MediaColor Deep, MediaColor Mid, MediaColor Bright, MediaColor Ink);

/// <summary>Gauge colours, ported from the macOS <c>GaugePalette</c>. Independent of the design tokens.</summary>
public static class GaugePalette
{
    /// <summary>
    /// The donut ring colours from 0 to 100% in steps of 2.5%: blue to 40%, blended to orange at
    /// 70%, orange to 80%, blended to red at 90%.
    /// </summary>
    public static IReadOnlyList<uint> DonutLight { get; } =
    [
        .. Enumerable.Repeat(0x3182F6u, 17),
        0x4D85E9, 0x6388DC, 0x768ACE, 0x888BC0, 0x988CB2, 0xA88BA3, 0xB78B94, 0xC68984, 0xD48772, 0xE3835E, 0xF17F44,
        .. Enumerable.Repeat(0xFF7A1Au, 5),
        0xFC6E31, 0xF8613F, 0xF5544A,
        .. Enumerable.Repeat(DonutRedLight, 5),
    ];

    public static IReadOnlyList<uint> DonutDark { get; } =
    [
        .. Enumerable.Repeat(0x1B6FE1u, 17),
        0x3C72D5, 0x5276C8, 0x6578BA, 0x7679AD, 0x867A9F, 0x957991, 0xA47982, 0xB27772, 0xC07560, 0xCF714C, 0xDC6C2F,
        .. Enumerable.Repeat(0xE56B0Au, 5),
        0xE75A16, 0xE24D2A, 0xDF3F38,
        .. Enumerable.Repeat(DonutRedDark, 5),
    ];

    public const uint DonutRedLight = 0xF14452;
    public const uint DonutRedDark = 0xDB2C41;

    /// <summary>From 90 to 95% the whole ring, not only its end, turns red.</summary>
    public static double DonutRedBlend(double utilization) => Math.Clamp((utilization - 90) / 5, 0, 1);

    public static IReadOnlyList<MediaColor> DonutStops(double redBlend, bool dark)
    {
        var red = dark ? DonutRedDark : DonutRedLight;
        return [.. (dark ? DonutDark : DonutLight).Select(stop => ColorHex.Rgb(MixHex(stop, red, redBlend)))];
    }

    public static GaugeLevelColors Colors(ThemeKind theme, UsageLevel level, bool dark) => theme switch
    {
        ThemeKind.Daangn or ThemeKind.Donut => DonutColors(level, dark),
        ThemeKind.Toss or ThemeKind.Halo => GlowColors(level, dark, brightLight: level switch
        {
            UsageLevel.Danger => 0xE37182,
            UsageLevel.Warning => 0xE47600,
            _ => 0x179DE0,
        }),
        ThemeKind.Hybrid or ThemeKind.Aura => GlowColors(level, dark, brightLight: level switch
        {
            UsageLevel.Danger => 0xFF8A9A,
            UsageLevel.Warning => 0xFFB347,
            _ => 0x44BBFF,
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
    };

    /// <summary>The most used colour of each app icon, the same in every gauge theme.</summary>
    public static MediaColor ProviderName(UsageProvider provider, bool dark) => provider switch
    {
        UsageProvider.Claude => ColorHex.Rgb(dark ? 0xC83E22u : 0xDD5236u),
        UsageProvider.Codex => ColorHex.Rgb(dark ? 0x4F5AE9u : 0x5E6EFEu),
        UsageProvider.Gemini => ColorHex.Rgb(0x407AE3),
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>
    /// Weekly mix colours. They avoid the warning orange and red, and neighbours stay
    /// distinguishable with colour vision deficiencies.
    /// </summary>
    public static MediaColor Segment(string key, bool dark) => key switch
    {
        "claude_code" => ColorHex.Rgb(dark ? 0x3987E5u : 0x2A78D6u),
        "chat" => ColorHex.Rgb(dark ? 0x199E70u : 0x1BAF7Au),
        "cowork" => ColorHex.Rgb(dark ? 0x9085E9u : 0x4A3AA7u),
        _ => ColorHex.Rgb(dark ? 0x8C8C8Cu : 0x8A877Fu),
    };

    /// <summary>Mixes two sRGB colours in linear light.</summary>
    public static uint MixHex(uint from, uint to, double amount)
    {
        if (amount <= 0)
        {
            return from;
        }

        if (amount >= 1)
        {
            return to;
        }

        return (Channel(16) << 16) | (Channel(8) << 8) | Channel(0);

        uint Channel(int shift)
        {
            var start = ToLinear(((from >> shift) & 0xFF) / 255d);
            var end = ToLinear(((to >> shift) & 0xFF) / 255d);
            var mixed = ToSrgb(start + ((end - start) * amount));
            return (uint)Math.Round(Math.Clamp(mixed, 0, 1) * 255, MidpointRounding.AwayFromZero);
        }
    }

    private static double ToLinear(double value) =>
        value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);

    private static double ToSrgb(double value) =>
        value <= 0.0031308 ? value * 12.92 : (1.055 * Math.Pow(value, 1 / 2.4)) - 0.055;

    private static GaugeLevelColors DonutColors(UsageLevel level, bool dark)
    {
        var color = ColorHex.Rgb(level switch
        {
            UsageLevel.Danger => dark ? DonutRedDark : DonutRedLight,
            UsageLevel.Warning => dark ? 0xE56B0Au : 0xFF7A1Au,
            _ => dark ? 0x1B6FE1u : 0x3182F6u,
        });
        return new(color, color, color, color);
    }

    private static GaugeLevelColors GlowColors(UsageLevel level, bool dark, uint brightLight) => (level, dark) switch
    {
        (UsageLevel.Danger, false) => Make(0xB3123A, 0xE1294F, brightLight, 0xB3123A),
        (UsageLevel.Danger, true) => Make(0xD6204A, 0xF0455F, 0xFF9AAA, 0xFF7A8F),
        (UsageLevel.Warning, false) => Make(0xC2410C, 0xF06418, brightLight, 0xC2410C),
        (UsageLevel.Warning, true) => Make(0xE8590C, 0xF57C1F, 0xFFC078, 0xFFA94D),
        (_, false) => Make(0x1149D4, 0x126EFF, brightLight, 0x1149D4),
        (_, true) => Make(0x126EFF, 0x2F8CFF, 0x7CD3FF, 0x6CC4FF),
    };

    private static GaugeLevelColors Make(uint deep, uint mid, uint bright, uint ink) =>
        new(ColorHex.Rgb(deep), ColorHex.Rgb(mid), ColorHex.Rgb(bright), ColorHex.Rgb(ink));
}
