using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// A tall gradient bar whose fill glows past its edges. The remaining time and the percentage are
/// as tall as the bar; where the fill covers them they switch to the background colour.
/// </summary>
public sealed class HaloBar : GaugeElement
{
    /// <summary>The space between the bar's ends and its text, as a share of the height.</summary>
    internal const double TextPadding = 0.24;

    private const double GlowOverhang = 2;
    private const double SegmentGap = 1;

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius),
        typeof(double),
        typeof(HaloBar),
        new FrameworkPropertyMetadata(8d, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly DrawingVisual _glow;
    private readonly DrawingVisual _sharp;

    public HaloBar()
    {
        _glow = AddBlurredLayer();
        _sharp = AddLayer();
    }

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    protected override string AccessibleText => $"{base.AccessibleText}, {Reading.TimerText}";

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        var fillWidth = size.Width * reading.Fraction;
        if (tokens.IsHighContrast || fillWidth <= 0)
        {
            Clear(_glow);
            return;
        }

        SetBlur(_glow, size.Height * (tokens.IsDark ? 0.28 : 0.23), tokens.IsDark ? 0.75 : 0.55);
        using var context = _glow.RenderOpen();
        var bounds = new Rect(0, -GlowOverhang, fillWidth, size.Height + (2 * GlowOverhang));
        PushRounded(context, bounds, Radius(size));
        DrawFill(context, bounds, tokens, reading);
        context.Pop();
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        using var context = _sharp.RenderOpen();
        var bar = new Rect(size);
        var fill = new Rect(0, 0, size.Width * reading.Fraction, size.Height);
        var labels = new Labels(reading, size.Height);
        if (tokens.IsHighContrast)
        {
            DrawHighContrast(context, tokens, reading, bar, fill, labels);
            return;
        }

        var colors = GaugePalette.Colors(tokens.Theme, reading.Level, tokens.IsDark);
        PushRounded(context, bar, Radius(size));
        context.DrawRectangle(colors.Mid.WithOpacity(tokens.IsDark ? 0.14 : 0.10).ToBrush(), null, bar);
        if (fill.Width > 0)
        {
            DrawFill(context, fill, tokens, reading);
        }

        labels.Draw(context, size, colors.Ink, fades: true);
        context.PushClip(new RectangleGeometry(fill));
        labels.Draw(context, size, tokens.Background, fades: true);
        context.Pop();
        context.Pop();
    }

    private static void DrawFill(DrawingContext context, Rect bounds, DesignTokens tokens, GaugeReading reading)
    {
        if (!reading.HasSegments)
        {
            context.DrawRectangle(FillBrush(tokens, reading.Level), null, bounds);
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

    private static MediaBrush FillBrush(DesignTokens tokens, UsageLevel level)
    {
        var colors = GaugePalette.Colors(tokens.Theme, level, tokens.IsDark);
        var brush = new LinearGradientBrush
        {
            StartPoint = new WpfPoint(0, 0),
            EndPoint = new WpfPoint(1, 0),
            GradientStops =
            [
                new GradientStop(colors.Deep, 0),
                new GradientStop(colors.Mid, 0.6),
                new GradientStop(colors.Bright, 1),
            ],
        };
        brush.Freeze();
        return brush;
    }

    private void DrawHighContrast(
        DrawingContext context,
        DesignTokens tokens,
        GaugeReading reading,
        Rect bar,
        Rect fill,
        Labels labels)
    {
        var radius = Radius(bar.Size);
        PushRounded(context, bar, radius);
        context.DrawRectangle(tokens.Background.ToBrush(), null, bar);
        context.DrawRectangle(tokens.Accent.ToBrush(), null, fill);
        foreach (var (_, start, _) in GaugeSegment.Spread(reading.Segments ?? [], fill.Width).Skip(1))
        {
            context.DrawRectangle(tokens.Background.ToBrush(), null, new Rect(start, 0, SegmentGap, bar.Height));
        }

        labels.Draw(context, bar.Size, tokens.TextPrimary, fades: false);
        context.PushClip(new RectangleGeometry(fill));
        labels.Draw(context, bar.Size, tokens.AccentForeground, fades: false);
        context.Pop();
        context.Pop();
        bar.Inflate(-0.5, -0.5);
        context.DrawRoundedRectangle(null, HighContrastOutline(tokens), bar, radius, radius);
    }

    private double Radius(WpfSize size) => Math.Min(CornerRadius, size.Height / 2);

    private static void PushRounded(DrawingContext context, Rect bounds, double radius) =>
        context.PushClip(new RectangleGeometry(bounds, radius, radius));

    /// <summary>Text whose round glyphs touch the top and bottom of the bar without being cut.</summary>
    private sealed class Labels
    {
        private readonly GaugeText _timer;
        private readonly GaugeText _percent;
        private readonly double _timerCentre;
        private readonly double _percentCentre;
        private readonly double _padding;

        public Labels(GaugeReading reading, double height)
        {
            var (timerCap, timerRaise) = GaugeText.TimerInk.Fit(height);
            var (percentCap, percentRaise) = GaugeText.PercentInk.Fit(height);
            _timer = GaugeText.Timer(reading.TimerText, timerCap);
            _percent = GaugeText.Percent(reading.Utilization, percentCap);
            _timerCentre = (height / 2) - timerRaise;
            _percentCentre = (height / 2) - percentRaise;
            _padding = Math.Round(height * TextPadding, MidpointRounding.AwayFromZero);
        }

        public void Draw(DrawingContext context, WpfSize size, MediaColor color, bool fades)
        {
            _timer.Draw(context, _padding, _timerCentre, color, fades);
            _percent.Draw(context, size.Width - _padding - _percent.Width, _percentCentre, color, fades);
        }
    }
}
