using System.Windows;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

public enum SettingsGlyph
{
    Layout,
    AlwaysOnTop,
    Spark,
    Character,
    Sensitivity,
    Animation,
    History,
    Pin,
    Startup,
    Window,
    Motion,
}

/// <summary>
/// The marks in the round icons of the settings cards, drawn as vectors on the 36 x 36 grid of the
/// circle. They match the SF Symbols of the macOS cards in meaning, size and place, and do not
/// depend on installed fonts.
/// </summary>
public sealed class SettingsGlyphIcon : FrameworkElement
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph),
        typeof(SettingsGlyph),
        typeof(SettingsGlyphIcon),
        new FrameworkPropertyMetadata(SettingsGlyph.Layout, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CircleBrushProperty = DependencyProperty.Register(
        nameof(CircleBrush),
        typeof(WpfBrush),
        typeof(SettingsGlyphIcon),
        new FrameworkPropertyMetadata(WpfBrushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GlyphBrushProperty = DependencyProperty.Register(
        nameof(GlyphBrush),
        typeof(WpfBrush),
        typeof(SettingsGlyphIcon),
        new FrameworkPropertyMetadata(WpfBrushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double GridSize = 36;
    private const double StrokeWidth = 1.3;

    private static readonly IReadOnlyDictionary<SettingsGlyph, Shape> Shapes =
        new Dictionary<SettingsGlyph, Shape>
        {
            [SettingsGlyph.Layout] = Shape.Create(
                "M10.6,13.2 H16.6 A0.9,0.9 0 0 1 17.5,14.1 V17.2 A0.9,0.9 0 0 1 16.6,18.1 H10.6 "
                + "A0.9,0.9 0 0 1 9.7,17.2 V14.1 A0.9,0.9 0 0 1 10.6,13.2 Z "
                + "M12,20.6 H17.3 A0.9,0.9 0 0 1 18.2,21.5 V23.3 A0.9,0.9 0 0 1 17.3,24.2 H12 "
                + "A0.9,0.9 0 0 1 11.1,23.3 V21.5 A0.9,0.9 0 0 1 12,20.6 Z "
                + "M21.6,14.4 H26 A0.9,0.9 0 0 1 26.9,15.3 V22.6 A0.9,0.9 0 0 1 26,23.5 H21.6 "
                + "A0.9,0.9 0 0 1 20.7,22.6 V15.3 A0.9,0.9 0 0 1 21.6,14.4 Z"),
            [SettingsGlyph.AlwaysOnTop] = Shape.Create(
                "M12.4,21.2 H12.2 A1.6,1.6 0 0 1 10.6,19.6 V13.4 A1.6,1.6 0 0 1 12.2,11.8 H20.8 "
                + "A1.6,1.6 0 0 1 22.4,13.4 V13.6 "
                + "M15.3,15.3 H24 A1.6,1.6 0 0 1 25.6,16.9 V22.8 A1.6,1.6 0 0 1 24,24.4 H15.3 "
                + "A1.6,1.6 0 0 1 13.7,22.8 V16.9 A1.6,1.6 0 0 1 15.3,15.3 Z"),
            [SettingsGlyph.Pin] = Shape.Create(
                "M14.2,11.1 H21.8 C21.8,12.6 20.6,13.1 20.2,13.4 V16.3 C22,17 22.7,18.7 22.7,20.6 H13.3 "
                + "C13.3,18.7 14,17 15.8,16.3 V13.4 C15.4,13.1 14.2,12.6 14.2,11.1 Z M18,20.9 V25.2"),
            [SettingsGlyph.Spark] = Shape.Create(
                stroke: null,
                "M20.1,10.6 L12.9,18.5 A0.35,0.35 0 0 0 13.2,19.1 H17 L15.1,25.1 "
                + "A0.35,0.35 0 0 0 15.7,25.5 L22.9,17.7 A0.35,0.35 0 0 0 22.6,17.1 H18.8 L20.7,11 "
                + "A0.35,0.35 0 0 0 20.1,10.6 Z"),
            [SettingsGlyph.Character] = Shape.Create(
                stroke: null,
                "M11,17.6 A1.65,2.3 0 1 1 14.3,17.6 A1.65,2.3 0 1 1 11,17.6 Z "
                + "M14.1,13.8 A1.7,2.35 0 1 1 17.5,13.8 A1.7,2.35 0 1 1 14.1,13.8 Z "
                + "M18.5,13.8 A1.7,2.35 0 1 1 21.9,13.8 A1.7,2.35 0 1 1 18.5,13.8 Z "
                + "M21.7,17.6 A1.65,2.3 0 1 1 25,17.6 A1.65,2.3 0 1 1 21.7,17.6 Z "
                + "M18,16.6 C20.2,16.6 20.6,18.8 21.7,19.9 C22.6,20.8 23.1,21.6 23.1,22.7 "
                + "C23.1,24.2 22.1,25 20.8,25 C19.8,25 19.1,24.5 18,24.5 C16.9,24.5 16.2,25 15.2,25 "
                + "C13.9,25 12.9,24.2 12.9,22.7 C12.9,21.6 13.4,20.8 14.3,19.9 C15.4,18.8 15.8,16.6 18,16.6 Z"),
            [SettingsGlyph.Sensitivity] = Shape.Create(
                "M12.1,18 A5.9,5.9 0 1 1 23.9,18 A5.9,5.9 0 1 1 12.1,18 Z",
                "M17.6,16.5 H18.4 L19,20.6 A1,1 0 1 1 17,20.6 Z "
                + "M17.4,14.4 A0.6,0.6 0 1 1 18.6,14.4 A0.6,0.6 0 1 1 17.4,14.4 Z "
                + "M15.1,15.3 A0.6,0.6 0 1 1 16.3,15.3 A0.6,0.6 0 1 1 15.1,15.3 Z "
                + "M19.7,15.3 A0.6,0.6 0 1 1 20.9,15.3 A0.6,0.6 0 1 1 19.7,15.3 Z "
                + "M14.1,17.4 A0.6,0.6 0 1 1 15.3,17.4 A0.6,0.6 0 1 1 14.1,17.4 Z "
                + "M20.7,17.4 A0.6,0.6 0 1 1 21.9,17.4 A0.6,0.6 0 1 1 20.7,17.4 Z"),
            [SettingsGlyph.Animation] = Shape.Create(
                "M14,18.2 L14.5,15.6 L17.6,15.3 L19.6,17.8 L22.4,17.1 "
                + "M16,20.9 L15.3,22.7 L12.7,25.3 M18.3,20.2 L20.4,21.6 L18.6,24.2",
                "M17.6,13 A1.55,1.55 0 1 1 20.7,13 A1.55,1.55 0 1 1 17.6,13 Z "
                + "M16.4,15 L18.8,15.4 L18.6,20.6 L15.6,20.4 Z"),
            [SettingsGlyph.History] = Shape.Create(
                "M11.7,12.7 V24.3 H24.7 M13.4,18.8 L16.1,17 L19.1,19.8 L23.8,16.8",
                "M14.9,17 A1.2,1.2 0 1 1 17.3,17 A1.2,1.2 0 1 1 14.9,17 Z "
                + "M17.9,19.8 A1.2,1.2 0 1 1 20.3,19.8 A1.2,1.2 0 1 1 17.9,19.8 Z "
                + "M22.6,16.8 A1.2,1.2 0 1 1 25,16.8 A1.2,1.2 0 1 1 22.6,16.8 Z"),
            [SettingsGlyph.Startup] = Shape.Create(
                "M14.6,13.6 A5.9,5.9 0 1 0 21.4,13.6 M18,11.6 V18"),
            [SettingsGlyph.Window] = Shape.Create(
                "M12.6,12.4 H23.4 A1.6,1.6 0 0 1 25,14 V22 A1.6,1.6 0 0 1 23.4,23.6 H12.6 "
                + "A1.6,1.6 0 0 1 11,22 V14 A1.6,1.6 0 0 1 12.6,12.4 Z M11,15.6 H25"),
            [SettingsGlyph.Motion] = Shape.Create(
                "M12.1,18 A5.9,5.9 0 1 1 23.9,18 A5.9,5.9 0 1 1 12.1,18 Z M16.3,15.8 V20.2 M19.7,15.8 V20.2"),
        };

    public SettingsGlyphIcon()
    {
        Width = GridSize;
        Height = GridSize;
        Focusable = false;
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    public SettingsGlyph Glyph
    {
        get => (SettingsGlyph)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public WpfBrush CircleBrush
    {
        get => (WpfBrush)GetValue(CircleBrushProperty);
        set => SetValue(CircleBrushProperty, value);
    }

    public WpfBrush GlyphBrush
    {
        get => (WpfBrush)GetValue(GlyphBrushProperty);
        set => SetValue(GlyphBrushProperty, value);
    }

    protected override WpfSize MeasureOverride(WpfSize availableSize) => new(GridSize, GridSize);

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        var scale = Math.Min(ActualWidth, ActualHeight) / GridSize;
        if (scale <= 0 || !Shapes.TryGetValue(Glyph, out var shape))
        {
            return;
        }

        const double radius = GridSize / 2;
        context.PushTransform(new TranslateTransform(
            (ActualWidth / 2) - (radius * scale), (ActualHeight / 2) - (radius * scale)));
        context.PushTransform(new ScaleTransform(scale, scale));
        context.DrawEllipse(CircleBrush, null, new WpfPoint(radius, radius), radius, radius);
        if (shape.Stroke is { } stroke)
        {
            context.DrawGeometry(null, new WpfPen(GlyphBrush, StrokeWidth)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            }, stroke);
        }

        if (shape.Fill is { } fill)
        {
            context.DrawGeometry(GlyphBrush, null, fill);
        }

        context.Pop();
        context.Pop();
    }

    private sealed record Shape(Geometry? Stroke, Geometry? Fill)
    {
        /// <summary>Parsed geometry is frozen, so every window can share it.</summary>
        public static Shape Create(string? stroke, string? fill = null) =>
            new(stroke is null ? null : Geometry.Parse(stroke), fill is null ? null : Geometry.Parse(fill));
    }
}
