using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfPen = System.Windows.Media.Pen;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

public enum ConnectionGlyphKind
{
    Person,
    Stop,
    Refresh,
    OpenExternal,
    Sync,
    ClockAlert,
    Alert,
    Link,
    Dot,
}

/// <summary>
/// The marks of the connection views, drawn as vectors on a 16 x 16 grid in the current text
/// colour. They carry no text, so the element that uses one needs an accessible name.
/// </summary>
public sealed class ConnectionGlyph : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind),
        typeof(ConnectionGlyphKind),
        typeof(ConnectionGlyph),
        new FrameworkPropertyMetadata(
            ConnectionGlyphKind.Link, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size),
        typeof(double),
        typeof(ConnectionGlyph),
        new FrameworkPropertyMetadata(
            16d,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner(typeof(ConnectionGlyph));

    private const double GridSize = 16;
    private const double StrokeWidth = 1.4;

    private static readonly IReadOnlyDictionary<ConnectionGlyphKind, Shape> Shapes =
        new Dictionary<ConnectionGlyphKind, Shape>
        {
            [ConnectionGlyphKind.Person] = Shape.Create(
                "M1,8 A7,7 0 1 1 15,8 A7,7 0 1 1 1,8 M3.4,13.1 C4.7,10.7 11.3,10.7 12.6,13.1",
                "M5.7,6.3 A2.3,2.3 0 1 1 10.3,6.3 A2.3,2.3 0 1 1 5.7,6.3 Z"),
            [ConnectionGlyphKind.Stop] = Shape.Create(
                "M1,8 A7,7 0 1 1 15,8 A7,7 0 1 1 1,8",
                "M5.6,6.3 A0.7,0.7 0 0 1 6.3,5.6 H9.7 A0.7,0.7 0 0 1 10.4,6.3 V9.7 A0.7,0.7 0 0 1 9.7,10.4 H6.3 A0.7,0.7 0 0 1 5.6,9.7 Z"),
            [ConnectionGlyphKind.Refresh] = Shape.Create(
                "M13.4,8.6 A5.4,5.4 0 1 1 11.6,4.2 M12,1.4 V4.6 H8.8"),
            [ConnectionGlyphKind.OpenExternal] = Shape.Create(
                "M2,5 A3,3 0 0 1 5,2 H11 A3,3 0 0 1 14,5 V11 A3,3 0 0 1 11,14 H5 A3,3 0 0 1 2,11 Z "
                + "M5.7,10.3 L10.3,5.7 M6.7,5.7 H10.3 V9.3"),
            [ConnectionGlyphKind.Sync] = Shape.Create(
                "M2.6,7.2 A5.5,5.5 0 0 1 12.6,5 M12.9,2 V5.2 H9.7 "
                + "M13.4,8.8 A5.5,5.5 0 0 1 3.4,11 M3.1,14 V10.8 H6.3"),
            [ConnectionGlyphKind.ClockAlert] = Shape.Create(
                "M12.3,8.2 A5.4,5.4 0 1 1 8,3.7 M7,6 V9.2 H9.6 M12.6,1.4 V4.2",
                "M11.75,6.3 A0.85,0.85 0 1 1 13.45,6.3 A0.85,0.85 0 1 1 11.75,6.3 Z"),
            [ConnectionGlyphKind.Alert] = Shape.Create(
                "M1.2,8 A6.8,6.8 0 1 1 14.8,8 A6.8,6.8 0 1 1 1.2,8 M8,4.4 V8.6",
                "M7.1,11.2 A0.9,0.9 0 1 1 8.9,11.2 A0.9,0.9 0 1 1 7.1,11.2 Z"),
            [ConnectionGlyphKind.Link] = Shape.Create(
                "M6.3,9.7 L9.7,6.3 M7.3,4.7 L9.1,2.9 A2.83,2.83 0 0 1 13.1,6.9 L11.3,8.7 "
                + "M8.7,11.3 L6.9,13.1 A2.83,2.83 0 0 1 2.9,9.1 L4.7,7.3"),
            [ConnectionGlyphKind.Dot] = Shape.Create(
                stroke: null,
                "M0,8 A8,8 0 1 1 16,8 A8,8 0 1 1 0,8 Z"),
        };

    public ConnectionGlyph()
    {
        Focusable = false;
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public ConnectionGlyphKind Kind
    {
        get => (ConnectionGlyphKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>Width and height of the mark.</summary>
    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public WpfBrush Foreground
    {
        get => (WpfBrush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override WpfSize MeasureOverride(WpfSize availableSize) => new(Size, Size);

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var scale = Size / GridSize;
        if (scale <= 0 || !Shapes.TryGetValue(Kind, out var shape))
        {
            return;
        }

        drawingContext.PushTransform(new TranslateTransform(
            (ActualWidth - Size) / 2, (ActualHeight - Size) / 2));
        drawingContext.PushTransform(new ScaleTransform(scale, scale));
        if (shape.Stroke is { } stroke)
        {
            drawingContext.DrawGeometry(null, new WpfPen(Foreground, StrokeWidth)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            }, stroke);
        }

        if (shape.Fill is { } fill)
        {
            drawingContext.DrawGeometry(Foreground, null, fill);
        }

        drawingContext.Pop();
        drawingContext.Pop();
    }

    private sealed record Shape(Geometry? Stroke, Geometry? Fill)
    {
        /// <summary>Parsed geometry is frozen, so every window can share it.</summary>
        public static Shape Create(string? stroke, string? fill = null) =>
            new(stroke is null ? null : Geometry.Parse(stroke), fill is null ? null : Geometry.Parse(fill));
    }
}
