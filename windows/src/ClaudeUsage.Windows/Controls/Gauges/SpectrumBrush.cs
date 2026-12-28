using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Windows.Design;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// The donut colours as a gradient around the centre, which WPF has no brush for. The colour
/// depends only on the angle, so one small picture serves every size.
/// </summary>
internal static class SpectrumBrush
{
    private const int PixelSize = 256;
    private const int BlendSteps = 50;
    private const int BytesPerPixel = 4;

    /// <summary>
    /// The colours jump from red to blue at 12 o'clock. For a partly filled ring the last few
    /// degrees are painted blue, so no red bleeds into the start of the arc.
    /// </summary>
    private const double SeamStart = 0.97;

    private static readonly ConcurrentDictionary<(bool Dark, int Blend, bool IsArc), BitmapSource> Pictures = new();

    /// <param name="isArc">True for the filled part, false for the full track.</param>
    public static ImageBrush Create(double diameter, double utilization, bool dark, bool isArc)
    {
        var blend = (int)Math.Round(GaugePalette.DonutRedBlend(utilization) * BlendSteps);
        var picture = Pictures.GetOrAdd((dark, blend, isArc), static key =>
            Paint(GaugePalette.DonutStops(key.Blend / (double)BlendSteps, key.Dark), key.IsArc));
        var brush = new ImageBrush(picture)
        {
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, diameter, diameter),
            Stretch = Stretch.Fill,
        };
        brush.Freeze();
        return brush;
    }

    internal static MediaColor ColorAt(IReadOnlyList<MediaColor> stops, double position)
    {
        var scaled = Math.Clamp(position, 0, 1) * (stops.Count - 1);
        var index = Math.Min((int)scaled, stops.Count - 2);
        var share = scaled - index;
        var from = stops[index];
        var to = stops[index + 1];
        return MediaColor.FromRgb(Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));

        byte Mix(byte start, byte end) => (byte)Math.Round(start + ((end - start) * share));
    }

    private static BitmapSource Paint(IReadOnlyList<MediaColor> stops, bool isArc)
    {
        var pixels = new byte[PixelSize * PixelSize * BytesPerPixel];
        const double Centre = PixelSize / 2d;
        for (var y = 0; y < PixelSize; y++)
        {
            for (var x = 0; x < PixelSize; x++)
            {
                var angle = Math.Atan2(x + 0.5 - Centre, Centre - y - 0.5) / (2 * Math.PI);
                var position = angle < 0 ? angle + 1 : angle;
                var color = isArc && position > SeamStart ? stops[0] : ColorAt(stops, position);
                var offset = ((y * PixelSize) + x) * BytesPerPixel;
                pixels[offset] = color.B;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.R;
                pixels[offset + 3] = byte.MaxValue;
            }
        }

        var picture = BitmapSource.Create(
            PixelSize,
            PixelSize,
            96,
            96,
            PixelFormats.Bgra32,
            palette: null,
            pixels,
            PixelSize * BytesPerPixel);
        picture.Freeze();
        return picture;
    }
}
