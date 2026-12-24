using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Design;

/// <summary>One line of gauge text, laid out once and drawn at any position and colour.</summary>
internal sealed class GaugeText
{
    private const double FadedOpacity = 0.5;
    private const double PercentTracking = -0.035;
    private const double NameTracking = -0.03;
    private const double SignSqueeze = 0.68;
    private const string TimerCharacters = "0123456789dhm:";

    private static readonly Lazy<InkRange> LazyTimerInk = new(() => GaugeFont.Timer.MeasureInk(TimerCharacters));
    private static readonly Lazy<(double Scale, double Raise)> LazySignFit = new(FitSign);

    private readonly IReadOnlyList<PlacedGlyph> _glyphs;

    private GaugeText(IReadOnlyList<PlacedGlyph> glyphs, double width, double capHeight)
    {
        _glyphs = glyphs;
        Width = width;
        CapHeight = capHeight;
    }

    public static InkRange TimerInk => LazyTimerInk.Value;

    public static InkRange PercentInk => GaugeFont.Percent.DigitInk;

    public double Width { get; }

    public double CapHeight { get; }

    /// <summary>
    /// The rounded value in bold digits followed by a narrow, half-strength "%". The sign is
    /// slightly reduced and raised so that it stays inside the height of the digits.
    /// </summary>
    public static GaugeText Percent(double value, double capHeight)
    {
        var font = GaugeFont.Percent;
        var size = capHeight / font.CapRatio;
        var line = new LineBuilder(font);
        line.Add(ViewModels.UsageStore.RoundedPercent(value), size, PercentTracking * size);
        var (scale, raise) = LazySignFit.Value;
        line.AddSqueezed('%', size * scale, SignSqueeze, raise * size);
        return line.Build(capHeight);
    }

    /// <summary>The remaining time with half-strength unit letters.</summary>
    public static GaugeText Timer(string text, double capHeight)
    {
        var line = new LineBuilder(GaugeFont.Timer);
        line.Add(text, capHeight / GaugeFont.Timer.CapRatio, tracking: 0, fadeLetters: true);
        return line.Build(capHeight);
    }

    /// <summary>A provider name of the gauge themes.</summary>
    public static GaugeText Name(string text, double fontSize)
    {
        var line = new LineBuilder(GaugeFont.Percent);
        line.Add(text, fontSize, NameTracking * fontSize);
        return line.Build(fontSize * GaugeFont.Percent.CapRatio);
    }

    /// <summary>Distance from the left edge to the first ink of the remaining time.</summary>
    public static double TimerLeadingInk(string text, double capHeight) =>
        text.Length == 0
            ? 0
            : GaugeFont.Timer.LeftBearing(GaugeFont.Timer.Glyph(text[0])) * capHeight / GaugeFont.Timer.CapRatio;

    /// <summary>Draws with the middle of the capitals at <paramref name="capCentre"/>.</summary>
    public void Draw(DrawingContext context, double x, double capCentre, MediaColor color, bool fades = true) =>
        Draw(
            context,
            x,
            capCentre,
            color.ToBrush(),
            fades ? color.WithOpacity(FadedOpacity).ToBrush() : color.ToBrush(),
            outline: null);

    /// <summary>Draws every glyph solid, optionally thickened. Used as the source of soft shadows.</summary>
    public void DrawSilhouette(DrawingContext context, double x, double capCentre, MediaColor color, double thickness)
    {
        var brush = color.ToBrush();
        Draw(context, x, capCentre, brush, brush, thickness > 0 ? brush : null, thickness);
    }

    private void Draw(
        DrawingContext context,
        double x,
        double capCentre,
        MediaBrush brush,
        MediaBrush faded,
        MediaBrush? outline,
        double thickness = 0)
    {
        var baseline = capCentre + (CapHeight / 2);
        foreach (var glyph in _glyphs)
        {
            var matrix = new Matrix(glyph.ScaleX, 0, 0, glyph.ScaleY, x + glyph.X, baseline - glyph.Raise);
            context.PushTransform(new MatrixTransform(matrix));
            // The pen is scaled together with the outline, so undo the font size here.
            var pen = outline is null
                ? null
                : new System.Windows.Media.Pen(outline, thickness / glyph.ScaleY) { LineJoin = PenLineJoin.Round };
            context.DrawGeometry(glyph.IsFaded ? faded : brush, pen, glyph.Outline);
            context.Pop();
        }
    }

    private static (double Scale, double Raise) FitSign()
    {
        var font = GaugeFont.Percent;
        var digits = font.DigitInk;
        var sign = font.MeasureInk("%");
        var scale = Math.Min(1, (digits.Top - digits.Bottom) / (sign.Top - sign.Bottom));
        return (scale, (digits.Top - (scale * sign.Top)) * font.CapRatio);
    }

    private readonly record struct PlacedGlyph(
        Geometry Outline,
        double X,
        double Raise,
        double ScaleX,
        double ScaleY,
        bool IsFaded);

    private sealed class LineBuilder(GaugeFont font)
    {
        private readonly List<PlacedGlyph> _glyphs = [];
        private double _x;

        public void Add(string text, double size, double tracking, bool fadeLetters = false)
        {
            foreach (var character in text)
            {
                var glyph = font.Glyph(character);
                var isFaded = fadeLetters && char.IsLetter(character);
                _glyphs.Add(new PlacedGlyph(font.Outline(glyph), _x, 0, size, size, isFaded));
                _x += (font.Advance(glyph) * size) + tracking;
            }
        }

        public void AddSqueezed(char character, double size, double squeeze, double raise)
        {
            var glyph = font.Glyph(character);
            _glyphs.Add(new PlacedGlyph(font.Outline(glyph), _x, raise, size * squeeze, size, IsFaded: true));
            _x += font.Advance(glyph) * size * squeeze;
        }

        public GaugeText Build(double capHeight) => new(_glyphs, _x, capHeight);
    }
}
