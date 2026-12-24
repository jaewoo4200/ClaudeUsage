using System.ComponentModel;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ClaudeUsage.Windows.Services;
using WpfBrush = System.Windows.Media.Brush;
using WpfPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The small "in progress" mark: eight spokes that turn. It stands still when Windows animations
/// are off, and stops working while it is not visible.
/// </summary>
public sealed class ConnectionSpinner : FrameworkElement
{
    public static readonly DependencyProperty ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner(typeof(ConnectionSpinner));

    private const double Diameter = 16;
    private const int SpokeCount = 8;
    private static readonly TimeSpan TurnDuration = TimeSpan.FromMilliseconds(900);

    private readonly RotateTransform _rotation = new(0, Diameter / 2, Diameter / 2);
    private readonly SystemMotionSettings _motion;
    private readonly SurfaceActivity _surface;

    public ConnectionSpinner()
        : this(SystemMotionSettings.Current)
    {
    }

    internal ConnectionSpinner(SystemMotionSettings motion)
    {
        _motion = motion ?? throw new ArgumentNullException(nameof(motion));
        Focusable = false;
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        _surface = new SurfaceActivity(this, _ => UpdateAnimation());
        PropertyChangedEventManager.AddHandler(
            _motion, OnMotionChanged, nameof(SystemMotionSettings.AnimationsEnabled));
    }

    public WpfBrush Foreground
    {
        get => (WpfBrush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    internal bool IsTurning { get; private set; }

    protected override WpfSize MeasureOverride(WpfSize availableSize) => new(Diameter, Diameter);

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.PushTransform(_rotation);
        var pen = new WpfPen(Foreground, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        for (var spoke = 0; spoke < SpokeCount; spoke++)
        {
            var angle = 2 * Math.PI * spoke / SpokeCount;
            drawingContext.PushOpacity(0.2 + (0.8 * spoke / (SpokeCount - 1)));
            drawingContext.DrawLine(pen, PointAt(angle, 3.6), PointAt(angle, 6.6));
            drawingContext.Pop();
        }

        drawingContext.Pop();
    }

    private static WpfPoint PointAt(double angle, double radius) =>
        new((Diameter / 2) + (Math.Cos(angle) * radius), (Diameter / 2) + (Math.Sin(angle) * radius));

    private void OnMotionChanged(object? sender, PropertyChangedEventArgs e) => UpdateAnimation();

    private void UpdateAnimation()
    {
        var shouldTurn = _surface.IsActive && _motion.AnimationsEnabled;
        if (shouldTurn == IsTurning)
        {
            return;
        }

        IsTurning = shouldTurn;
        _rotation.BeginAnimation(RotateTransform.AngleProperty, shouldTurn
            ? new DoubleAnimation(0, 360, TurnDuration) { RepeatBehavior = RepeatBehavior.Forever }
            : null);
    }
}
