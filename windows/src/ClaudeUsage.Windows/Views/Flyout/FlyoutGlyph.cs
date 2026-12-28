using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfPen = System.Windows.Media.Pen;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Views.Flyout;

internal enum FlyoutGlyphKind
{
    /// <summary>A dashed square: hides the widget.</summary>
    HideWidget,

    /// <summary>Two squares: shows the widget.</summary>
    ShowWidget,

    /// <summary>The sum sign of the token details.</summary>
    Tokens,

    History,
    Settings,
    Refresh,
    SignOut,
    Quit,
    Warning,
}

/// <summary>
/// The marks of the flyout, drawn as vectors on a 16 x 16 canvas in the current text colour and
/// placed on it like the macOS symbols in their row. The element that uses one needs a name for
/// screen readers.
/// </summary>
internal sealed class FlyoutGlyph : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind),
        typeof(FlyoutGlyphKind),
        typeof(FlyoutGlyph),
        new FrameworkPropertyMetadata(
            FlyoutGlyphKind.HideWidget,
            FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner(typeof(FlyoutGlyph));

    private const double CanvasSize = 16;

    private static readonly Dictionary<FlyoutGlyphKind, Mark> Marks = new()
    {
        [FlyoutGlyphKind.HideWidget] = new(1.1, "M1.5,5.3 V4.7 A1.8,1.8 0 0 1 3.3,2.9 H3.9 M5.5,2.9 H7.5 "
            + "M9.1,2.9 H9.7 A1.8,1.8 0 0 1 11.5,4.7 V5.3 M11.5,6.9 V8.9 M11.5,10.5 V11.1 "
            + "A1.8,1.8 0 0 1 9.7,12.9 H9.1 M7.5,12.9 H5.5 M3.9,12.9 H3.3 A1.8,1.8 0 0 1 1.5,11.1 V10.5 "
            + "M1.5,8.9 V6.9"),
        [FlyoutGlyphKind.ShowWidget] = new(1.05, "M3.6,10.7 H3 A1.5,1.5 0 0 1 1.5,9.2 V5 A1.5,1.5 0 0 1 3,3.5 "
            + "H7.2 A1.5,1.5 0 0 1 8.7,5 V5.5 "
            + "M6,6.4 H10 A1.5,1.5 0 0 1 11.5,7.9 V12 A1.5,1.5 0 0 1 10,13.5 H6 A1.5,1.5 0 0 1 4.5,12 V7.9 "
            + "A1.5,1.5 0 0 1 6,6.4 Z"),
        [FlyoutGlyphKind.Tokens] = new(1.3, "M10.8,3.6 H5 L9,8.5 L5,13.35 H10.8"),
        [FlyoutGlyphKind.History] = new(1.1, "M0.8,2.5 V13.5 H12.8 M0.9,8.5 L4.5,7 L7.7,9.4 L11.8,6.4",
            "M3.4,7 A1.1,1.1 0 1 1 5.6,7 A1.1,1.1 0 1 1 3.4,7 Z M6.6,9.4 A1.1,1.1 0 1 1 8.8,9.4 "
            + "A1.1,1.1 0 1 1 6.6,9.4 Z M10.7,6.4 A1.1,1.1 0 1 1 12.9,6.4 A1.1,1.1 0 1 1 10.7,6.4 Z"),
        [FlyoutGlyphKind.Settings] = new(1.05, Gear()),
        [FlyoutGlyphKind.Refresh] = new(1.2, "M11.76,8.67 A4.2,4.2 0 1 1 7.6,5.05 H9.5 "
            + "M7.3,2.7 L9.6,5.05 L7.3,7.4"),
        [FlyoutGlyphKind.SignOut] = new(1.05, "M9.35,6 V4.4 A1.85,1.85 0 0 0 7.5,2.55 H3 A1.85,1.85 0 0 0 1.15,4.4 "
            + "V11.65 A1.85,1.85 0 0 0 3,13.5 H7.5 A1.85,1.85 0 0 0 9.35,11.65 V10.4 "
            + "M5.9,8.2 H13.2 M11.4,6.4 L13.3,8.2 L11.4,10"),
        [FlyoutGlyphKind.Quit] = new(1.2, "M8,3 V7.9 M4.55,4.6 A5.1,5.1 0 1 0 11.45,4.6"),
        [FlyoutGlyphKind.Warning] = new(0, null, "F0 M8,1.7 C8.6,1.7 9.1,2 9.4,2.5 L14.9,12.1 "
            + "C15.5,13.1 14.8,14.3 13.6,14.3 H2.4 C1.2,14.3 0.5,13.1 1.1,12.1 L6.6,2.5 C6.9,2 7.4,1.7 8,1.7 Z "
            + "M7.2,5.6 L7.45,9.6 A0.55,0.55 0 0 0 8.55,9.6 L8.8,5.6 A0.8,0.8 0 0 0 7.2,5.6 Z "
            + "M7.1,11.9 A0.9,0.9 0 1 1 8.9,11.9 A0.9,0.9 0 1 1 7.1,11.9 Z"),
    };

    public FlyoutGlyph()
    {
        Focusable = false;
        IsHitTestVisible = false;
        Width = CanvasSize;
        Height = CanvasSize;
    }

    public FlyoutGlyphKind Kind
    {
        get => (FlyoutGlyphKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public WpfBrush Foreground
    {
        get => (WpfBrush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override WpfSize MeasureOverride(WpfSize availableSize) => new(CanvasSize, CanvasSize);

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var mark = Marks[Kind];
        if (mark.Outline is { } outline)
        {
            drawingContext.DrawGeometry(null, new WpfPen(Foreground, mark.Stroke)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            }, outline);
        }

        if (mark.Fill is { } fill)
        {
            drawingContext.DrawGeometry(Foreground, null, fill);
        }
    }

    /// <summary>A toothed ring with a small hub on three spokes.</summary>
    private static string Gear()
    {
        const double centerX = 7.6;
        const double centerY = 8.4;
        const double hub = 1.1;
        const double ring = 5.05;
        const double tip = 6.2;
        const int teeth = 18;
        const int spokes = 3;

        string At(double turn, double radius) => string.Create(
            CultureInfo.InvariantCulture,
            $"{centerX + (Math.Cos(turn * 2 * Math.PI) * radius):0.###},{centerY + (Math.Sin(turn * 2 * Math.PI) * radius):0.###}");
        string Circle(double radius) => string.Create(
            CultureInfo.InvariantCulture,
            $"M{At(0, radius)} A{radius},{radius} 0 1 1 {At(0.5, radius)} A{radius},{radius} 0 1 1 {At(0, radius)} Z ");

        var path = new StringBuilder(Circle(ring)).Append(Circle(hub));
        for (var spoke = 0; spoke < spokes; spoke++)
        {
            var turn = (double)spoke / spokes;
            path.Append('M').Append(At(turn, hub)).Append(" L").Append(At(turn, ring)).Append(' ');
        }

        for (var tooth = 0; tooth < teeth; tooth++)
        {
            var turn = (double)tooth / teeth;
            path.Append('M').Append(At(turn, ring)).Append(" L").Append(At(turn, tip)).Append(' ');
        }

        return path.ToString();
    }

    /// <summary>Parsed geometry is frozen, so every window can share it.</summary>
    private sealed class Mark(double stroke, string? outline, string? fill = null)
    {
        public double Stroke { get; } = stroke;

        public Geometry? Outline { get; } = outline is null ? null : Geometry.Parse(outline);

        public Geometry? Fill { get; } = fill is null ? null : Geometry.Parse(fill);
    }
}
