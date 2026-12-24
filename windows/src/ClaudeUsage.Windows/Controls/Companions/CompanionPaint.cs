using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>Frozen brushes. Colours are given as fractions, the way the macOS source writes them.</summary>
internal static class CompanionPaint
{
    public static Color Rgb(double red, double green, double blue, double opacity = 1) =>
        Color.FromArgb(ToByte(opacity), ToByte(red), ToByte(green), ToByte(blue));

    public static Color WithOpacity(Color color, double opacity) =>
        Color.FromArgb(ToByte(color.A / 255d * opacity), color.R, color.G, color.B);

    public static Brush Fill(Color color) => Freeze(new SolidColorBrush(color));

    public static Brush Fill(double red, double green, double blue, double opacity = 1) =>
        Fill(Rgb(red, green, blue, opacity));

    public static Brush White(double opacity) => Fill(1, 1, 1, opacity);

    public static Brush Black(double opacity) => Fill(0, 0, 0, opacity);

    /// <summary>
    /// A gradient between two points of the shape's own coordinates. WPF's relative mapping would
    /// slant the colour bands of a shape that is not square.
    /// </summary>
    public static Brush Gradient(Color start, Color end, Point from, Point to) =>
        Freeze(new LinearGradientBrush(start, end, from, to) { MappingMode = BrushMappingMode.Absolute });

    public static Brush Vertical(Color top, Color bottom, double from, double to) =>
        Gradient(top, bottom, new Point(0, from), new Point(0, to));

    private static byte ToByte(double fraction) => (byte)Math.Round(Math.Clamp(fraction, 0, 1) * 255);

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}

/// <summary>A line that is centred on the outline of a shape, as on macOS.</summary>
internal readonly record struct Outline(Brush Brush, double Width);
