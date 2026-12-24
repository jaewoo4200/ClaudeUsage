using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaBrush = System.Windows.Media.Brush;
using MediaColors = System.Windows.Media.Colors;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// No bar at all: light spreads from the left as far as the limit is used, with the remaining time
/// and the percentage on top. A soft shadow in the background colour keeps the text readable.
/// </summary>
public sealed class AuraGauge : GaugeElement
{
    private const double GlowOverhangX = 6;
    private const double GlowOverhangY = 4;
    private const double GlowBlur = 0.31;
    private const double SegmentGap = 1;

    // SwiftUI applies the three shadows one after another, each to the result of the previous one.
    // Thicker outlines stand in for the earlier shadows.
    private static readonly (double Blur, double Thickness, double Strength)[] Shadows =
    [
        (7, 5, 0.7),
        (3.5, 1.5, 1),
        (1, 0, 1),
    ];

    public static readonly DependencyProperty TimerInkStartProperty = DependencyProperty.Register(
        nameof(TimerInkStart),
        typeof(double),
        typeof(AuraGauge),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly DrawingVisual _glow;
    private readonly DrawingVisual[] _shadows;
    private readonly DrawingVisual _sharp;

    public AuraGauge()
    {
        _glow = AddBlurredLayer();
        _shadows = [.. Shadows.Select(_ => AddLayer())];
        _sharp = AddLayer();
    }

    /// <summary>
    /// Where the first ink of the remaining time starts, so that it lines up with the first letter
    /// of the label above.
    /// </summary>
    public double TimerInkStart
    {
        get => (double)GetValue(TimerInkStartProperty);
        set => SetValue(TimerInkStartProperty, value);
    }

    protected override string AccessibleText => $"{base.AccessibleText}, {Reading.TimerText}";

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        if (tokens.IsHighContrast)
        {
            Clear(_glow);
            return;
        }

        SetBlur(_glow, size.Height * GlowBlur, tokens.IsDark ? 0.9 : 0.75);
        using var context = _glow.RenderOpen();
        var bounds = GlowBounds(reading, size);
        var radius = Math.Min(bounds.Width, bounds.Height) / 2;
        context.PushClip(new RectangleGeometry(bounds, radius, radius));
        DrawFill(context, bounds, tokens, reading);
        context.Pop();
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        var timer = GaugeText.Timer(reading.TimerText, size.Height);
        var percent = GaugeText.Percent(reading.Utilization, size.Height);
        var timerX = TimerInkStart - GaugeText.TimerLeadingInk(reading.TimerText, size.Height);
        var padding = Math.Round(size.Height * HaloBar.TextPadding, MidpointRounding.AwayFromZero);
        var percentX = size.Width - padding - percent.Width;
        var centre = size.Height / 2;
        if (tokens.IsHighContrast)
        {
            Array.ForEach(_shadows, Clear);
            using var plain = _sharp.RenderOpen();
            DrawHighContrastFill(plain, tokens, reading, size);
            DrawHighContrastText(plain, tokens, reading, size, context =>
            {
                timer.Draw(context.Drawing, padding, centre, context.Color, fades: false);
                percent.Draw(context.Drawing, percentX, centre, context.Color, fades: false);
            });
            return;
        }

        DrawShadows(tokens, (context, color, thickness) =>
        {
            timer.DrawSilhouette(context, timerX, centre, color, thickness);
            percent.DrawSilhouette(context, percentX, centre, color, thickness);
        });
        using var sharp = _sharp.RenderOpen();
        timer.Draw(sharp, timerX, centre, tokens.IsDark ? MediaColors.White : ColorHex.Rgb(0x1D1D1F));
        percent.Draw(sharp, percentX, centre, GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark).Ink);
    }

    internal static Rect GlowBounds(GaugeReading reading, WpfSize size) => new(
        -GlowOverhangX,
        -GlowOverhangY,
        (size.Width * reading.Fraction) + (2 * GlowOverhangX),
        size.Height + (2 * GlowOverhangY));

    internal static MediaBrush GlowBrush(GaugeLevelColors colors)
    {
        var brush = new RadialGradientBrush
        {
            Center = new WpfPoint(0, 0.5),
            GradientOrigin = new WpfPoint(0, 0.5),
            RadiusX = 1.2,
            RadiusY = 1.2,
            GradientStops =
            [
                new GradientStop(colors.Deep, 0),
                new GradientStop(colors.Mid, 0.45),
                new GradientStop(colors.Bright.WithOpacity(0.9), 0.75),
                new GradientStop(colors.Bright.WithOpacity(0), 1),
            ],
        };
        brush.Freeze();
        return brush;
    }

    private static void DrawFill(DrawingContext context, Rect bounds, DesignTokens tokens, GaugeReading reading)
    {
        if (!reading.HasSegments)
        {
            var colors = GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark);
            context.DrawRectangle(GlowBrush(colors), null, bounds);
            return;
        }

        foreach (var (segment, start, length) in GaugeSegment.Spread(reading.Segments!, bounds.Width))
        {
            context.DrawRectangle(
                segment.Color.ToBrush(),
                null,
                new Rect(bounds.X + start, bounds.Y, length, bounds.Height));
        }
    }

    private void DrawShadows(DesignTokens tokens, Action<DrawingContext, System.Windows.Media.Color, double> draw)
    {
        var color = tokens.IsDark ? MediaColors.Black : MediaColors.White;
        var opacity = tokens.IsDark ? 0.75 : 0.95;
        for (var index = 0; index < Shadows.Length; index++)
        {
            var (blur, thickness, strength) = Shadows[index];
            SetBlur(_shadows[index], blur, opacity * strength);
            using var context = _shadows[index].RenderOpen();
            draw(context, color, thickness);
        }
    }

    private static void DrawHighContrastFill(
        DrawingContext context,
        DesignTokens tokens,
        GaugeReading reading,
        WpfSize size)
    {
        var fillWidth = size.Width * reading.Fraction;
        context.DrawRectangle(tokens.Background.ToBrush(), null, new Rect(size));
        context.DrawRectangle(tokens.Accent.ToBrush(), null, new Rect(0, 0, fillWidth, size.Height));
        foreach (var (_, start, _) in GaugeSegment.Spread(reading.Segments ?? [], fillWidth).Skip(1))
        {
            context.DrawRectangle(tokens.Background.ToBrush(), null, new Rect(start, 0, SegmentGap, size.Height));
        }

        context.DrawRectangle(null, HighContrastOutline(tokens), new Rect(0.5, 0.5, size.Width - 1, size.Height - 1));
    }

    private static void DrawHighContrastText(
        DrawingContext context,
        DesignTokens tokens,
        GaugeReading reading,
        WpfSize size,
        Action<(DrawingContext Drawing, System.Windows.Media.Color Color)> draw)
    {
        var fillWidth = size.Width * reading.Fraction;
        context.PushClip(new RectangleGeometry(new Rect(fillWidth, 0, size.Width - fillWidth, size.Height)));
        draw((context, tokens.TextPrimary));
        context.Pop();
        context.PushClip(new RectangleGeometry(new Rect(0, 0, fillWidth, size.Height)));
        draw((context, tokens.AccentForeground));
        context.Pop();
    }
}
