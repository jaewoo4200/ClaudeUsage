using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// The round gauge of the Daangn theme. As on macOS the line is centred on the edge of the
/// element, so half of it lies outside.
/// </summary>
public sealed class UsageRing : GaugeElement
{
    private const double LabelRatio = 0.28;
    private const double FullCircle = 0.9999;

    public static readonly DependencyProperty LineWidthProperty = DependencyProperty.Register(
        nameof(LineWidth),
        typeof(double),
        typeof(UsageRing),
        new FrameworkPropertyMetadata(6d, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly DrawingVisual _ring;

    public UsageRing() => _ring = AddLayer();

    public double LineWidth
    {
        get => (double)GetValue(LineWidthProperty);
        set => SetValue(LineWidthProperty, value);
    }

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        var radius = Math.Min(size.Width, size.Height) / 2;
        var centre = new WpfPoint(size.Width / 2, size.Height / 2);
        using var context = _ring.RenderOpen();
        DrawTrack(context, tokens, reading, centre, radius);
        DrawArc(context, tokens, reading, centre, radius);
        DrawLabel(context, tokens, centre, radius * 2);
    }

    private void DrawTrack(
        DrawingContext context,
        DesignTokens tokens,
        GaugeReading reading,
        WpfPoint centre,
        double radius)
    {
        if (!tokens.IsHighContrast)
        {
            var track = new MediaPen(tokens.RingTrackOf(reading.Level).ToBrush(), LineWidth);
            context.DrawEllipse(null, track, centre, radius, radius);
            return;
        }

        var outline = HighContrastOutline(tokens);
        var half = (LineWidth / 2) + 0.5;
        context.DrawEllipse(null, outline, centre, radius + half, radius + half);
        context.DrawEllipse(null, outline, centre, radius - half, radius - half);
    }

    private void DrawArc(
        DrawingContext context,
        DesignTokens tokens,
        GaugeReading reading,
        WpfPoint centre,
        double radius)
    {
        if (reading.Fraction <= 0)
        {
            return;
        }

        var pen = new MediaPen(tokens.ColorOf(reading.Level).ToBrush(), LineWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        if (reading.Fraction >= FullCircle)
        {
            context.DrawEllipse(null, pen, centre, radius, radius);
            return;
        }

        var arc = new StreamGeometry();
        using (var figure = arc.Open())
        {
            figure.BeginFigure(RingGeometry.PointAt(centre, radius, 0), isFilled: false, isClosed: false);
            figure.ArcTo(
                RingGeometry.PointAt(centre, radius, reading.Fraction),
                new WpfSize(radius, radius),
                0,
                reading.Fraction > 0.5,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: false);
        }

        arc.Freeze();
        context.DrawGeometry(null, pen, arc);
    }

    private void DrawLabel(DrawingContext context, DesignTokens tokens, WpfPoint centre, double diameter)
    {
        var size = diameter * LabelRatio;
        var label = new FormattedText(
            AccessibleText,
            CultureInfo.InvariantCulture,
            System.Windows.FlowDirection.LeftToRight,
            UiText.HeavyTypeface,
            size,
            tokens.TextPrimary.ToBrush(),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var capCentre = label.Baseline - (UiText.CapRatio * size / 2);
        context.DrawText(label, new WpfPoint(centre.X - (label.Width / 2), centre.Y - capCentre));
    }
}
