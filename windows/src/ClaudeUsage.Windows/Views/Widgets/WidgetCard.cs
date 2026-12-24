using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfPen = System.Windows.Media.Pen;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// The rounded surface behind a widget. It cuts its content only at its own outline, because the
/// glow of the Halo and Aura gauges reaches far beyond their rows.
/// </summary>
internal sealed class WidgetCard : Decorator
{
    public static readonly DependencyProperty FillProperty = Register<WpfBrush?>("Fill", null);

    public static readonly DependencyProperty StrokeProperty = Register<WpfBrush?>("Stroke", null);

    public static readonly DependencyProperty CornersProperty = Register("Corners", default(CornerRadius));

    private RectangleGeometry? _outline;

    public WidgetCard()
    {
        SetResourceReference(FillProperty, "WidgetPanelBackgroundBrush");
        SetResourceReference(StrokeProperty, "BorderBrush");
        SetResourceReference(CornersProperty, "WidgetOuterCornerRadius");
    }

    private double Radius => ((CornerRadius)GetValue(CornersProperty)).TopLeft;

    protected override WpfSize ArrangeOverride(WpfSize arrangeSize)
    {
        var size = base.ArrangeOverride(arrangeSize);
        ClipContent(new Rect(size));
        return size;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var area = new Rect(RenderSize);
        if (area.Width < 1 || area.Height < 1)
        {
            return;
        }

        drawingContext.DrawRoundedRectangle((WpfBrush?)GetValue(FillProperty), null, area, Radius, Radius);
        area.Inflate(-0.5, -0.5);
        drawingContext.DrawRoundedRectangle(
            null,
            new WpfPen((WpfBrush?)GetValue(StrokeProperty), 1),
            area,
            Radius - 0.5,
            Radius - 0.5);
    }

    private void ClipContent(Rect area)
    {
        if (Child is not { } child)
        {
            return;
        }

        if (_outline is null || _outline.Rect != area || !_outline.RadiusX.Equals(Radius))
        {
            _outline = new RectangleGeometry(area, Radius, Radius);
            _outline.Freeze();
        }

        // Also when the outline is the same, because the child may be a new one.
        child.Clip = _outline;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) => DependencyProperty.Register(
        name,
        typeof(T),
        typeof(WidgetCard),
        new FrameworkPropertyMetadata(
            defaultValue,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsArrange));
}
