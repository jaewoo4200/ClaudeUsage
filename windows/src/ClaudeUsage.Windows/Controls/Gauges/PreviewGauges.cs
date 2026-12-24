using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>Base of the miniatures in the theme list, which only show a percentage at the right.</summary>
internal abstract class GaugeSample : GaugeElement
{
    private readonly GaugeText _percent;

    protected GaugeSample(double fontSize)
    {
        Reading = new GaugeReading(SettingsThemePreview.SampleUtilization);
        _percent = GaugeText.Name(AccessibleText, fontSize);
    }

    protected void DrawText(DrawingContext context, WpfSize size, double padding, MediaColor color) =>
        _percent.Draw(context, size.Width - padding - _percent.Width, size.Height / 2, color, fades: false);

    /// <summary>The fill, an outline, and the text in the colour that belongs to each side.</summary>
    protected void DrawHighContrast(DrawingContext context, DesignTokens tokens, double padding, double radius)
    {
        var bounds = new Rect(RenderSize);
        var fill = new Rect(0, 0, bounds.Width * Reading.Fraction, bounds.Height);
        context.PushClip(new RectangleGeometry(bounds, radius, radius));
        context.DrawRectangle(tokens.Accent.ToBrush(), null, fill);
        DrawText(context, bounds.Size, padding, tokens.TextPrimary);
        context.Pop();
        bounds.Inflate(-0.5, -0.5);
        context.DrawRoundedRectangle(null, HighContrastOutline(tokens), bounds, radius, radius);
    }
}

/// <summary>The Halo theme in the theme list.</summary>
internal sealed class HaloSample : GaugeSample
{
    private const double BlurShare = 1 / 4d;

    private readonly DrawingVisual _glow;
    private readonly DrawingVisual _sharp;
    private readonly double _cornerRadius;

    public HaloSample(double cornerRadius, double fontSize)
        : base(fontSize)
    {
        _cornerRadius = cornerRadius;
        _glow = AddBlurredLayer();
        _sharp = AddLayer();
    }

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        if (tokens.IsHighContrast)
        {
            Clear(_glow);
            return;
        }

        SetBlur(_glow, size.Height * BlurShare, tokens.IsDark ? 0.75 : 0.55);
        var colors = GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark);
        using var context = _glow.RenderOpen();
        context.DrawRoundedRectangle(
            Gradient([new GradientStop(colors.Deep, 0), new GradientStop(colors.Mid, 1)]),
            null,
            new Rect(0, 0, size.Width * reading.Fraction, size.Height),
            _cornerRadius,
            _cornerRadius);
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        using var context = _sharp.RenderOpen();
        if (tokens.IsHighContrast)
        {
            DrawHighContrast(context, tokens, _cornerRadius, _cornerRadius);
            return;
        }

        var colors = GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark);
        context.PushClip(new RectangleGeometry(new Rect(size), _cornerRadius, _cornerRadius));
        context.DrawRectangle(colors.Mid.WithOpacity(tokens.IsDark ? 0.14 : 0.10).ToBrush(), null, new Rect(size));
        var fill = Gradient(
        [
            new GradientStop(colors.Deep, 0),
            new GradientStop(colors.Mid, 0.6),
            new GradientStop(colors.Bright, 1),
        ]);
        context.DrawRectangle(fill, null, new Rect(0, 0, size.Width * reading.Fraction, size.Height));
        DrawText(context, size, _cornerRadius, colors.Ink);
        context.Pop();
    }

    private static LinearGradientBrush Gradient(GradientStopCollection stops)
    {
        var brush = new LinearGradientBrush(stops, new WpfPoint(0, 0), new WpfPoint(1, 0));
        brush.Freeze();
        return brush;
    }
}

/// <summary>The Aura theme in the theme list.</summary>
internal sealed class AuraSample : GaugeSample
{
    private const double GlowWidth = 26 / 40d;
    private const double BlurShare = 4 / 14d;

    private readonly DrawingVisual _glow;
    private readonly DrawingVisual _shadow;
    private readonly DrawingVisual _sharp;

    public AuraSample(double fontSize)
        : base(fontSize)
    {
        _glow = AddBlurredLayer();
        _shadow = AddLayer();
        _sharp = AddLayer();
    }

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        if (tokens.IsHighContrast)
        {
            Clear(_glow);
            return;
        }

        SetBlur(_glow, size.Height * BlurShare, tokens.IsDark ? 0.9 : 0.75);
        var colors = GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark);
        var brush = new RadialGradientBrush(
        [
            new GradientStop(colors.Deep, 0),
            new GradientStop(colors.Mid, 0.45),
            new GradientStop(colors.Bright.WithOpacity(0), 1),
        ])
        {
            Center = new WpfPoint(0, 0.5),
            GradientOrigin = new WpfPoint(0, 0.5),
            RadiusX = 1.2,
            RadiusY = 1.2,
        };
        brush.Freeze();
        using var context = _glow.RenderOpen();
        var bounds = new Rect(0, 0, size.Width * GlowWidth, size.Height);
        context.DrawRoundedRectangle(brush, null, bounds, size.Height / 2, size.Height / 2);
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        if (tokens.IsHighContrast)
        {
            Clear(_shadow);
            using var plain = _sharp.RenderOpen();
            DrawHighContrast(plain, tokens, padding: 2, size.Height / 2);
            return;
        }

        SetBlur(_shadow, 3.5, tokens.IsDark ? 0.75 : 0.95);
        using (var shadow = _shadow.RenderOpen())
        {
            DrawText(shadow, size, 0, tokens.IsDark ? MediaColors.Black : MediaColors.White);
        }

        using var context = _sharp.RenderOpen();
        DrawText(context, size, 0, GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark).Ink);
    }
}
