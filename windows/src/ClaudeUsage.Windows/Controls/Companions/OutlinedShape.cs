using System.Windows.Media;
using System.Windows.Shapes;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// A shape with a fixed box whose line is centred on the outline. WPF's own rectangle and ellipse
/// draw the line inside the box, which makes stroked parts smaller than on macOS.
/// </summary>
internal sealed class OutlinedShape : Shape
{
    private readonly Geometry _geometry;

    public OutlinedShape(Geometry geometry, Size size)
    {
        _geometry = geometry;
        Width = size.Width;
        Height = size.Height;
    }

    protected override Geometry DefiningGeometry => _geometry;

    // The base pass prepares the geometry. It also asks for room for the line outside the box, and
    // layout would then clip what does not fit. Asking for the box only avoids that.
    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        return new Size(Width, Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        base.ArrangeOverride(finalSize);
        return finalSize;
    }
}
