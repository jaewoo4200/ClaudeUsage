using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// The sum mark of the token rows and buttons, drawn on a 14 by 14 canvas. It takes its color
/// from <see cref="Shape.Stroke"/> and scales with its width and height.
/// </summary>
public sealed class TokenSumIcon : Shape
{
    private const double CanvasSize = 14;

    private static readonly Geometry Sum = CreateSum();

    public TokenSumIcon()
    {
        Width = CanvasSize;
        Height = CanvasSize;
        StrokeThickness = 1.6;
        StrokeStartLineCap = PenLineCap.Round;
        StrokeEndLineCap = PenLineCap.Round;
        StrokeLineJoin = PenLineJoin.Round;
        Focusable = false;
    }

    protected override Geometry DefiningGeometry => Sum;

    // The base class prepares the geometry to draw in its own measure and arrange passes.
    protected override WpfSize MeasureOverride(WpfSize constraint)
    {
        _ = base.MeasureOverride(constraint);
        return new WpfSize(
            Math.Min(CanvasSize, constraint.Width),
            Math.Min(CanvasSize, constraint.Height));
    }

    protected override WpfSize ArrangeOverride(WpfSize finalSize)
    {
        _ = base.ArrangeOverride(finalSize);
        return finalSize;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.PushTransform(new ScaleTransform(
            RenderSize.Width / CanvasSize,
            RenderSize.Height / CanvasSize));
        base.OnRender(drawingContext);
        drawingContext.Pop();
    }

    private static Geometry CreateSum()
    {
        var geometry = Geometry.Parse("M 11.5,2 H 3 L 7,7 L 3,12 H 11.5");
        geometry.Freeze();
        return geometry;
    }
}
