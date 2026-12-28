using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>The slim bar of the Toss and Hybrid themes. Hybrid fades slightly towards the end.</summary>
public sealed class UsageBar : GaugeElement
{
    private readonly DrawingVisual _bar;

    public UsageBar() => _bar = AddLayer();

    protected override void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
    }

    protected override void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size)
    {
        var color = tokens.ColorOf(reading.Level);
        var bounds = new Rect(size);
        var radius = size.Height / 2;
        using var context = _bar.RenderOpen();
        var track = tokens.IsHighContrast ? tokens.Background : tokens.LinearTrackOf(reading.Level);
        context.DrawRoundedRectangle(track.ToBrush(), null, bounds, radius, radius);
        if (reading.Fraction > 0)
        {
            System.Windows.Media.Brush fill = tokens.Theme is ThemeKind.Hybrid && !tokens.IsHighContrast
                ? ThemeBrushes.LevelGradient(color)
                : color.ToBrush();
            var filled = new Rect(0, 0, size.Width * reading.Fraction, size.Height);
            context.DrawRoundedRectangle(fill, null, filled, radius, radius);
        }

        if (tokens.IsHighContrast)
        {
            bounds.Inflate(-0.5, -0.5);
            context.DrawRoundedRectangle(null, HighContrastOutline(tokens), bounds, radius, radius);
        }
    }
}
