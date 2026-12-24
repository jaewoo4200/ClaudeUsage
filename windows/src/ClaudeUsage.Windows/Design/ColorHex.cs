using System.Collections.Concurrent;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Design;

/// <summary>Short forms for the colour notation of the design tables.</summary>
internal static class ColorHex
{
    private static readonly ConcurrentDictionary<MediaColor, SolidColorBrush> Brushes = new();

    public static MediaColor Rgb(uint hex) =>
        MediaColor.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    public static MediaColor WithOpacity(this MediaColor color, double opacity) =>
        MediaColor.FromArgb(
            (byte)Math.Round(color.A * Math.Clamp(opacity, 0, 1), MidpointRounding.AwayFromZero),
            color.R,
            color.G,
            color.B);

    /// <summary>A shared frozen brush, so rows do not allocate one per redraw.</summary>
    public static SolidColorBrush ToBrush(this MediaColor color) => Brushes.GetOrAdd(color, static value =>
    {
        var brush = new SolidColorBrush(value);
        brush.Freeze();
        return brush;
    });
}
