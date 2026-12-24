using System.Drawing;
using System.Drawing.Drawing2D;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Design;

namespace ClaudeUsage.Windows.Services.Tray;

/// <summary>
/// Draws a number that fills the icon and, below it, a line in the colour of its provider. Both
/// have whole pixels as upper and lower edges, which keeps them sharp at 16 pixels.
/// </summary>
internal static class TrayIconRenderer
{
    private const double StripShare = 2.0 / 16;
    private const double GapShare = 1.0 / 16;
    private const double DigitShare = 11.0 / 16;

    /// <summary>Digits that would have to be squeezed more than this get a condensed font.</summary>
    private const float TightestSqueeze = 0.82f;

    /// <summary>The caller owns the icon.</summary>
    public static Icon Render(TrayIconContent content, TaskbarAppearance appearance)
    {
        using var bitmap = Draw(content, appearance);
        return IconFile.ToIcon(bitmap);
    }

    internal static Bitmap Draw(TrayIconContent content, TaskbarAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(appearance);
        var size = appearance.IconSize;
        var strip = Pixels(size, StripShare);
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        using (var stripBrush = new SolidBrush(appearance.ContrastColor ?? ColorOf(content.Provider)))
        {
            graphics.FillRectangle(stripBrush, 0, size - strip, size, strip);
        }

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var textBrush = new SolidBrush(ColorOf(content.Tone, appearance));
        using var text = Place(content, size, size - strip - Pixels(size, GapShare));
        graphics.FillPath(textBrush, text);
        return bitmap;
    }

    internal static Color ColorOf(TrayTextTone tone, TaskbarAppearance appearance) =>
        appearance.ContrastColor ?? tone switch
        {
            TrayTextTone.Warning => Opaque(appearance.IsLight ? 0xFF9500 : 0xFF9F0A),
            TrayTextTone.Danger => Opaque(appearance.IsLight ? 0xFF3B30 : 0xFF453A),
            TrayTextTone.Muted => Opaque(appearance.IsLight ? 0x616161 : 0xB8B8B8),
            _ => appearance.IsLight ? Color.Black : Color.White,
        };

    internal static Color ColorOf(UsageProvider provider)
    {
        var color = GaugePalette.ProviderName(provider, dark: false);
        return Color.FromArgb(color.R, color.G, color.B);
    }

    private static Color Opaque(int rgb) => Color.FromArgb(unchecked((int)0xFF000000) | rgb);

    private static int Pixels(int size, double share) =>
        (int)Math.Round(size * share, MidpointRounding.AwayFromZero);

    /// <param name="baseline">Where the digits stand, in pixels from the top.</param>
    private static GraphicsPath Place(TrayIconContent content, int size, int baseline)
    {
        var height = Pixels(size, DigitShare);
        using var wide = TextOutline.Create(content.Text, content.Weight, isCondensed: false);
        if (wide.WidthAt(height) * TightestSqueeze <= size)
        {
            return wide.Place(size, baseline, height);
        }

        using var condensed = TextOutline.Create(content.Text, content.Weight, isCondensed: true);
        return condensed.Place(size, baseline, height);
    }

    /// <summary>The shape of a text that stands on the line y = 0, in units of its font.</summary>
    private sealed class TextOutline : IDisposable
    {
        /// <summary>Any size works, because the shape is scaled to whole pixels afterwards.</summary>
        private const float EmSize = 100;

        /// <summary>A digit with a flat top and bottom, so that its height is the digit height.</summary>
        private const string FlatDigit = "7";

        private readonly GraphicsPath _path;
        private readonly RectangleF _bounds;
        private readonly float _digitHeight;

        private TextOutline(string text, FontFamily family, FontStyle style)
        {
            _path = Shape(text, family, style);
            _bounds = _path.GetBounds();
            using var digit = Shape(FlatDigit, family, style);
            _digitHeight = digit.GetBounds().Height;
        }

        public static TextOutline Create(string text, TrayTextWeight weight, bool isCondensed)
        {
            var (name, style) = (weight, isCondensed) switch
            {
                (TrayTextWeight.SemiBold, false) => ("Segoe UI Semibold", FontStyle.Regular),
                (TrayTextWeight.Bold, false) => ("Segoe UI", FontStyle.Bold),
                (_, false) => ("Segoe UI Black", FontStyle.Regular),
                (TrayTextWeight.SemiBold, true) => ("Bahnschrift SemiBold Condensed", FontStyle.Regular),
                (_, true) => ("Bahnschrift Condensed", FontStyle.Bold),
            };
            using var family = FindFamily(name);
            return new TextOutline(text, family, style);
        }

        public float WidthAt(int height) => _bounds.Width * height / _digitHeight;

        /// <summary>Centres the text and squeezes it when it is too wide.</summary>
        public GraphicsPath Place(int size, int baseline, int height)
        {
            var scale = height / _digitHeight;
            using var transform = new Matrix();
            transform.Translate(size / 2f, baseline);
            transform.Scale(scale * Math.Min(1, size / WidthAt(height)), scale);
            transform.Translate(-(_bounds.Left + (_bounds.Width / 2)), 0);
            var placed = (GraphicsPath)_path.Clone();
            placed.Transform(transform);
            return placed;
        }

        public void Dispose() => _path.Dispose();

        private static GraphicsPath Shape(string text, FontFamily family, FontStyle style)
        {
            var ascent = EmSize * family.GetCellAscent(style) / family.GetEmHeight(style);
            var path = new GraphicsPath(FillMode.Winding);
            path.AddString(
                text,
                family,
                (int)style,
                EmSize,
                new PointF(0, -ascent),
                StringFormat.GenericTypographic);
            return path;
        }

        private static FontFamily FindFamily(string name)
        {
            try
            {
                return new FontFamily(name);
            }
            catch (ArgumentException)
            {
                // The font is part of Windows but can be removed.
                return new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif);
            }
        }
    }
}
