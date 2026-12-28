using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// The canvas a companion is drawn on. It is 100 units wide, so a unit is one hundredth of the
/// avatar size and the macOS fractions can be read off directly.
/// </summary>
internal sealed class CompanionScene
{
    public const double Side = 100;

    private readonly List<MotionChannel> _channels = [];
    private Canvas _target;

    public CompanionScene(CompanionArtworkKey key)
    {
        Key = key;
        State = CompanionPaint.Fill(key.Palette.State);
        Root = NewCanvas();
        _target = Root;
    }

    public CompanionArtworkKey Key { get; }

    public PetMood Mood => Key.Mood;

    /// <summary>The colour of the current mood.</summary>
    public Brush State { get; }

    public Canvas Root { get; }

    public IReadOnlyList<MotionChannel> Channels => _channels;

    /// <summary>Converts a width that macOS gives in points, whatever the avatar size.</summary>
    public double Points(double points) => points * Side / Key.AvatarSize;

    /// <summary>A line that scales with the avatar but never gets thinner than some points.</summary>
    public double AtLeast(double points, double units) => Math.Max(Points(points), units);

    public Shape RoundedRectangle(Rect bounds, double radius, Brush? fill, Outline? outline = null, string? id = null) =>
        Place(CompanionGeometry.ContinuousRectangle(new Rect(bounds.Size), radius), bounds, fill, outline, id);

    public Shape Capsule(Rect bounds, Brush? fill, Outline? outline = null, string? id = null) =>
        Place(CompanionGeometry.Capsule(new Rect(bounds.Size)), bounds, fill, outline, id);

    public Shape Oval(Rect bounds, Brush? fill, Outline? outline = null, string? id = null)
    {
        if (outline is not null)
        {
            return Place(CompanionGeometry.Ellipse(new Rect(bounds.Size)), bounds, fill, outline, id);
        }

        return Place(new Ellipse { Width = bounds.Width, Height = bounds.Height, Fill = fill }, bounds.TopLeft, id);
    }

    public Shape Circle(Point center, double diameter, Brush? fill, Outline? outline = null, string? id = null) =>
        Oval(Around(center, diameter, diameter), fill, outline, id);

    /// <summary>A small square with plain corners.</summary>
    public Shape Pixel(Rect bounds, double radius, Brush fill, string id) => Place(
        new Rectangle { Width = bounds.Width, Height = bounds.Height, RadiusX = radius, RadiusY = radius, Fill = fill },
        bounds.TopLeft,
        id);

    public Polygon Polygon(Brush fill, string? id, params Point[] points) =>
        Add(new Polygon { Points = [.. points], Fill = fill }, id);

    public Line Line(Point from, Point to, Outline outline, string? id = null) => Add(
        new Line
        {
            X1 = from.X,
            Y1 = from.Y,
            X2 = to.X,
            Y2 = to.Y,
            Stroke = outline.Brush,
            StrokeThickness = outline.Width,
        },
        id);

    /// <summary>A path in scene coordinates. Lines have round ends unless told otherwise.</summary>
    public Path Path(
        Geometry geometry,
        Brush? fill,
        Outline? outline = null,
        string? id = null,
        PenLineCap cap = PenLineCap.Round,
        PenLineJoin join = PenLineJoin.Round) => Add(
        new Path
        {
            Data = geometry,
            Fill = fill,
            Stroke = outline?.Brush,
            StrokeThickness = outline?.Width ?? 0,
            StrokeStartLineCap = cap,
            StrokeEndLineCap = cap,
            StrokeLineJoin = join,
        },
        id);

    /// <summary>A capital letter whose visible middle is at <paramref name="center"/>.</summary>
    public TextBlock Label(string text, Point center, double fontSize, string id)
    {
        var label = new TextBlock
        {
            Text = text,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontWeight = FontWeights.Black,
            FontSize = fontSize,
            Foreground = CompanionPaint.White(1),
        };
        label.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var capitalMiddle = label.BaselineOffset - fontSize * CapitalHeight / 2;
        return Place(label, new Point(center.X - label.DesiredSize.Width / 2, center.Y - capitalMiddle), id);
    }

    /// <summary>Everything drawn by <paramref name="draw"/> becomes one part that can move.</summary>
    public Canvas Group(Action draw, string? id = null)
    {
        var group = Add(NewCanvas(), id);
        DrawInto(group, draw);
        return group;
    }

    /// <summary>A group with its own box and coordinates.</summary>
    public Canvas Group(Rect bounds, Action draw, string? id = null)
    {
        var group = Place(new Canvas { Width = bounds.Width, Height = bounds.Height }, bounds.TopLeft, id);
        DrawInto(group, draw);
        return group;
    }

    /// <summary>Casts the shadow of this one part, also onto the parts below it.</summary>
    public static T Shadow<T>(T part, Color color, double opacity, double radius)
        where T : UIElement
    {
        var shadow = new DropShadowEffect
        {
            Color = Color.FromRgb(color.R, color.G, color.B),
            Opacity = opacity * color.A / 255,
            BlurRadius = radius * ShadowBlurPerRadius,
            ShadowDepth = 0,
        };
        shadow.Freeze();
        part.Effect = shadow;
        return part;
    }

    /// <summary>Turns a part with the pose, about a point given as a fraction of its own box.</summary>
    public void Rotate(
        FrameworkElement part,
        Point origin,
        Func<CompanionPose, double> angle,
        MimoLoopPart loop = default)
    {
        var transform = new RotateTransform();
        part.RenderTransformOrigin = origin;
        part.RenderTransform = transform;
        Animate(transform, RotateTransform.AngleProperty, angle, loop);
    }

    /// <summary>Moves a part up and down with the pose.</summary>
    public void Lift(FrameworkElement part, Func<CompanionPose, double> offset, MimoLoopPart loop = default)
    {
        var transform = new TranslateTransform();
        part.RenderTransform = transform;
        Animate(transform, TranslateTransform.YProperty, offset, loop);
    }

    public void Fade(FrameworkElement part, Func<CompanionPose, double> opacity, MimoLoopPart loop = default) =>
        Animate(part, UIElement.OpacityProperty, opacity, loop);

    /// <summary>Grows a part with the pulse about a point of the scene.</summary>
    public void Pulse(FrameworkElement part, Point center, bool heightOnly = false)
    {
        var transform = new ScaleTransform { CenterX = center.X, CenterY = center.Y };
        part.RenderTransform = transform;
        Animate(transform, ScaleTransform.ScaleYProperty, pose => pose.Pulse, MimoLoopPart.Light);
        if (!heightOnly)
        {
            Animate(transform, ScaleTransform.ScaleXProperty, pose => pose.Pulse, MimoLoopPart.Light);
        }
    }

    public void Animate(
        IAnimatable target,
        DependencyProperty property,
        Func<CompanionPose, double> value,
        MimoLoopPart loop) => _channels.Add(new MotionChannel(target, property, value, loop));

    public static Rect Around(Point center, double width, double height) =>
        new(center.X - width / 2, center.Y - height / 2, width, height);

    // SwiftUI's radius and WPF's blur radius describe the same glow at this ratio. It was chosen by
    // comparing the cloud with the picture in docs/assets/companion-lineup.png.
    private const double ShadowBlurPerRadius = 2;
    private const double CapitalHeight = 0.7;

    private Shape Place(Geometry geometry, Rect bounds, Brush? fill, Outline? outline, string? id) => Place(
        new OutlinedShape(geometry, bounds.Size)
        {
            Fill = fill,
            Stroke = outline?.Brush,
            StrokeThickness = outline?.Width ?? 0,
        },
        bounds.TopLeft,
        id);

    private T Place<T>(T element, Point topLeft, string? id)
        where T : FrameworkElement
    {
        Canvas.SetLeft(element, topLeft.X);
        Canvas.SetTop(element, topLeft.Y);
        return Add(element, id);
    }

    private T Add<T>(T element, string? id)
        where T : FrameworkElement
    {
        if (id is not null)
        {
            AutomationProperties.SetAutomationId(element, id);
        }

        _target.Children.Add(element);
        return element;
    }

    private void DrawInto(Canvas group, Action draw)
    {
        var outer = _target;
        _target = group;
        draw();
        _target = outer;
    }

    private static Canvas NewCanvas() => new() { Width = Side, Height = Side };
}
