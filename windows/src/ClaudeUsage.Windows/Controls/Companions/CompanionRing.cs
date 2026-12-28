using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// The usage ring around a companion. Both lines are centred on the edge of the avatar, so half of
/// their width lies outside the element. Nothing above it may clip.
/// </summary>
internal sealed class CompanionRing : FrameworkElement
{
    private const double SmallestFraction = 0.04;

    public static readonly DependencyProperty TrackProperty = Register(nameof(Track), typeof(Brush), null);

    public static readonly DependencyProperty ProgressProperty = Register(nameof(Progress), typeof(Brush), null);

    public static readonly DependencyProperty PressureProperty = Register(nameof(Pressure), typeof(double), 0d);

    public Brush? Track
    {
        get => (Brush?)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    public Brush? Progress
    {
        get => (Brush?)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public double Pressure
    {
        get => (double)GetValue(PressureProperty);
        set => SetValue(PressureProperty, value);
    }

    public static double LineWidth(double avatarSize) => Math.Max(2, avatarSize * 0.055);

    /// <summary>A ring is never quite empty, so its colour always shows.</summary>
    public static double Fraction(double pressure) => Math.Clamp(pressure / 100, SmallestFraction, 1);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var size = Math.Min(RenderSize.Width, RenderSize.Height);
        if (size <= 0)
        {
            return;
        }

        var center = new Point(RenderSize.Width / 2, RenderSize.Height / 2);
        var width = LineWidth(size);
        drawingContext.DrawEllipse(null, new Pen(Track, width), center, size / 2, size / 2);
        var pen = new Pen(Progress, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        drawingContext.DrawGeometry(null, pen, CompanionGeometry.Arc(center, size / 2, Fraction(Pressure)));
    }

    private static DependencyProperty Register(string name, Type type, object? defaultValue) =>
        DependencyProperty.Register(
            name,
            type,
            typeof(CompanionRing),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
