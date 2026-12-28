using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// A thick ring with straight ends. Its colours are fixed to the angle, from blue through orange
/// to red, and the filled part glows.
/// </summary>
public sealed class DonutGauge : GaugeElement
{
    private const double Thickness = 0.22;
    private const double SegmentGap = 1;

    private readonly DrawingVisual _track;
    private readonly DrawingVisual _glow;
    private readonly DrawingVisual _sharp;

    public DonutGauge()
    {
        _track = AddLayer();
        _glow = AddBlurredLayer();
        _sharp = AddLayer();
    }

    internal static double LineWidth(double diameter) =>
        Math.Round(diameter * Thickness, 1, MidpointRounding.AwayFromZero);

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        if (tokens.IsHighContrast || reading.HasSegments || reading.Fraction <= 0)
        {
            Clear(_glow);
            return;
        }

        var ring = Ring.Fit(size);
        SetBlur(_glow, ring.Diameter / (tokens.IsDark ? 7.5 : 8.5), tokens.IsDark ? 0.85 : 0.6);
        using var context = _glow.RenderOpen();
        DrawFilledArc(context, ring, tokens, reading);
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        var ring = Ring.Fit(size);
        if (tokens.IsHighContrast)
        {
            Clear(_track);
            DrawHighContrast(tokens, reading, ring);
            return;
        }

        using (var track = _track.RenderOpen())
        {
            track.PushTransform(ring.Offset);
            track.PushOpacity(tokens.IsDark ? 0.2 : 0.16);
            var brush = SpectrumBrush.Create(ring.Diameter, reading.Utilization, tokens.IsDark, isArc: false);
            track.DrawGeometry(brush, null, ring.Full);
        }

        using var context = _sharp.RenderOpen();
        if (!reading.HasSegments)
        {
            DrawFilledArc(context, ring, tokens, reading);
            return;
        }

        context.PushTransform(ring.Offset);
        foreach (var (segment, start, length) in GaugeSegment.Spread(reading.Segments!, reading.Fraction))
        {
            if (length > 0)
            {
                context.DrawGeometry(segment.Color.ToBrush(), null, ring.Sector(start, start + length));
            }
        }
    }

    private static void DrawFilledArc(DrawingContext context, Ring ring, DesignTokens tokens, GaugeReading reading)
    {
        if (reading.Fraction <= 0)
        {
            return;
        }

        context.PushTransform(ring.Offset);
        var brush = SpectrumBrush.Create(ring.Diameter, reading.Utilization, tokens.IsDark, isArc: true);
        context.DrawGeometry(brush, null, ring.Sector(0, reading.Fraction));
        context.Pop();
    }

    private void DrawHighContrast(DesignTokens tokens, GaugeReading reading, Ring ring)
    {
        using var context = _sharp.RenderOpen();
        context.PushTransform(ring.Offset);
        context.DrawGeometry(tokens.Background.ToBrush(), null, ring.Full);
        if (reading.Fraction > 0)
        {
            context.DrawGeometry(tokens.Accent.ToBrush(), null, ring.Sector(0, reading.Fraction));
        }

        var gap = new System.Windows.Media.Pen(tokens.Background.ToBrush(), SegmentGap);
        foreach (var (_, start, _) in GaugeSegment.Spread(reading.Segments ?? [], reading.Fraction).Skip(1))
        {
            context.DrawLine(gap, ring.PointAt(ring.InnerRadius, start), ring.PointAt(ring.OuterRadius, start));
        }

        var outline = HighContrastOutline(tokens);
        context.DrawEllipse(null, outline, ring.Centre, ring.OuterRadius - 0.5, ring.OuterRadius - 0.5);
        context.DrawEllipse(null, outline, ring.Centre, ring.InnerRadius + 0.5, ring.InnerRadius + 0.5);
    }

    private readonly record struct Ring(double Diameter, TranslateTransform Offset)
    {
        public double OuterRadius => Diameter / 2;

        public double InnerRadius => OuterRadius - LineWidth(Diameter);

        public WpfPoint Centre => new(OuterRadius, OuterRadius);

        public Geometry Full => RingGeometry.Ring(Centre, OuterRadius, InnerRadius);

        public static Ring Fit(WpfSize size)
        {
            var diameter = Math.Min(size.Width, size.Height);
            return new(diameter, new TranslateTransform((size.Width - diameter) / 2, (size.Height - diameter) / 2));
        }

        public Geometry Sector(double from, double to) =>
            RingGeometry.Sector(Centre, OuterRadius, InnerRadius, from, to);

        public WpfPoint PointAt(double radius, double position) =>
            RingGeometry.PointAt(Centre, radius, position);
    }
}
