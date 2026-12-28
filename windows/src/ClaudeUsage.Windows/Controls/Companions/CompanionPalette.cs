using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>The theme colours a companion uses. Two palettes are equal when they look the same.</summary>
internal readonly record struct CompanionPalette(
    Color State,
    Color Level,
    Color AccentSecondary,
    Color BodyStart,
    Color BodyEnd)
{
    public const string AccentSecondaryKey = "AccentSecondaryBrush";
    public const string BodyKey = "AppIconGradientBrush";
    public const string RingTrackKey = "AccentMutedBrush";

    private const double WarningPressure = 70;
    private const double DangerPressure = 90;
    private static readonly Color DefaultAccent = Color.FromRgb(0xFF, 0x6F, 0x0F);

    /// <summary>The resource key of a mood's colour.</summary>
    public static string StateKey(PetMood mood) => mood switch
    {
        PetMood.Waiting => "TertiaryTextBrush",
        PetMood.Calm or PetMood.Refreshed => "SuccessBrush",
        PetMood.Focused => "AccentBrush",
        PetMood.Sleepy => "WarningBrush",
        PetMood.Tired => "DangerBrush",
        _ => throw new ArgumentOutOfRangeException(nameof(mood), mood, null),
    };

    /// <summary>
    /// The resource key of a usage level's colour. The accent of every theme is also its colour
    /// for a low level.
    /// </summary>
    public static string LevelKey(double pressure) => pressure switch
    {
        >= DangerPressure => "DangerBrush",
        >= WarningPressure => "WarningBrush",
        _ => "AccentBrush",
    };

    public static CompanionPalette From(Brush? state, Brush? level, Brush? secondary, Brush? body)
    {
        var (start, end) = body switch
        {
            GradientBrush { GradientStops.Count: > 0 } gradient =>
                (gradient.GradientStops[0].Color, gradient.GradientStops[^1].Color),
            _ => (Solid(body), Solid(body)),
        };
        return new CompanionPalette(Solid(state), Solid(level), Solid(secondary), start, end);
    }

    private static Color Solid(Brush? brush) => brush is SolidColorBrush solid
        ? CompanionPaint.WithOpacity(solid.Color, solid.Opacity)
        : DefaultAccent;
}
