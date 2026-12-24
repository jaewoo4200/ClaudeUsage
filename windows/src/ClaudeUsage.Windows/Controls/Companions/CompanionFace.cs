using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// Two eyes above a mouth, centred together. All sizes are parts of the face size. The heights of
/// the marks are those of the text symbols macOS lays out, which are taller than what they show.
/// </summary>
internal static class CompanionFace
{
    private const double EyeGap = 0.105;
    private const double PartGap = 0.025;
    private const double FocusedEyeAngle = 11;

    private readonly record struct Metrics(double EyeWidth, double EyeHeight, double MouthHeight, double MouthOffset = 0);

    public static void Draw(CompanionScene scene, Point center, double size, Brush color)
    {
        var metrics = MetricsFor(scene);
        var gap = Math.Max(scene.Points(1), PartGap * size);
        var total = (metrics.EyeHeight + metrics.MouthHeight) * size + gap;
        var eyeY = center.Y - total / 2 + metrics.EyeHeight * size / 2;
        var mouthY = center.Y + total / 2 - (metrics.MouthHeight / 2 - metrics.MouthOffset) * size;
        var eyeX = (metrics.EyeWidth + EyeGap) * size / 2;

        var eyes = scene.Group(
            () =>
            {
                Eye(scene, new Point(center.X - eyeX, eyeY), size, color, -FocusedEyeAngle);
                Eye(scene, new Point(center.X + eyeX, eyeY), size, color, FocusedEyeAngle);
            },
            "Companion.Face.Eyes");
        AnimateEyes(scene, eyes, new Point(center.X, eyeY));
        Mouth(scene, new Point(center.X, mouthY), size, color);
    }

    private static Metrics MetricsFor(CompanionScene scene) => scene.Mood switch
    {
        PetMood.Waiting => new Metrics(0.045, 0.045, 0.028),
        PetMood.Calm => new Metrics(0.09, 0.038, 0.024),
        PetMood.Focused => new Metrics(0.09, 0.032, 0.028),
        PetMood.Sleepy => new Metrics(0.09, 0.025, 0.02),
        PetMood.Tired => new Metrics(0.109, 0.126, scene.Key.Kind == CompanionKind.Mimo ? 0.045 : 0.044),
        // The check mark shows slightly below the middle of its line of text.
        PetMood.Refreshed => new Metrics(0.09, 0.038, 0.085, 0.0055),
        _ => throw new ArgumentOutOfRangeException(nameof(scene), scene.Mood, null),
    };

    private static void AnimateEyes(CompanionScene scene, System.Windows.FrameworkElement eyes, Point center)
    {
        var blink = new ScaleTransform { CenterX = center.X, CenterY = center.Y };
        var glance = new TranslateTransform();
        eyes.RenderTransform = new TransformGroup { Children = [blink, glance] };
        scene.Animate(
            glance,
            TranslateTransform.XProperty,
            pose => pose.EyeShift * CompanionScene.Side,
            MimoLoopPart.Eyes);
        scene.Animate(blink, ScaleTransform.ScaleYProperty, pose => pose.BlinkScale, MimoLoopPart.Eyelids);
    }

    private static void Eye(CompanionScene scene, Point center, double size, Brush color, double focusedAngle)
    {
        switch (scene.Mood)
        {
            case PetMood.Waiting:
                scene.Circle(center, 0.045 * size, color);
                break;
            case PetMood.Tired:
                Cross(scene, center, size, color);
                break;
            default:
                var height = scene.Mood switch
                {
                    PetMood.Focused => 0.032,
                    PetMood.Sleepy => 0.025,
                    _ => 0.038,
                };
                var eye = scene.Capsule(CompanionScene.Around(center, 0.09 * size, height * size), color);
                if (scene.Mood == PetMood.Focused)
                {
                    eye.RenderTransformOrigin = new Point(0.5, 0.5);
                    eye.RenderTransform = new RotateTransform(focusedAngle);
                }

                break;
        }
    }

    private static void Mouth(CompanionScene scene, Point center, double size, Brush color)
    {
        switch (scene.Mood)
        {
            case PetMood.Waiting or PetMood.Focused:
                scene.Circle(center, 0.028 * size, color);
                break;
            case PetMood.Calm:
                scene.Capsule(CompanionScene.Around(center, 0.10 * size, 0.024 * size), color);
                break;
            case PetMood.Sleepy:
                scene.Capsule(CompanionScene.Around(center, 0.075 * size, 0.02 * size), color);
                break;
            case PetMood.Refreshed:
                Check(scene, center, size, color);
                break;
            case PetMood.Tired when scene.Key.Kind == CompanionKind.Mimo:
                Wave(scene, center, size, color);
                break;
            case PetMood.Tired:
                scene.Capsule(CompanionScene.Around(center, 0.067 * size, 0.013 * size), color);
                break;
        }
    }

    private static void Cross(CompanionScene scene, Point center, double size, Brush color)
    {
        var reach = 0.028 * size;
        var geometry = new GeometryGroup
        {
            Children =
            [
                new LineGeometry(
                    new Point(center.X - reach, center.Y - reach),
                    new Point(center.X + reach, center.Y + reach)),
                new LineGeometry(
                    new Point(center.X + reach, center.Y - reach),
                    new Point(center.X - reach, center.Y + reach)),
            ],
        };
        geometry.Freeze();
        scene.Path(geometry, null, new Outline(color, 0.017 * size));
    }

    private static void Check(CompanionScene scene, Point center, double size, Brush color) => scene.Path(
        Polyline(
            new Point(center.X - 0.0265 * size, center.Y + 0.0045 * size),
            new Point(center.X - 0.007 * size, center.Y + 0.0225 * size),
            new Point(center.X + 0.0265 * size, center.Y - 0.0225 * size)),
        null,
        new Outline(color, 0.016 * size));

    private static void Wave(CompanionScene scene, Point center, double size, Brush color)
    {
        const double width = 0.12;
        const double height = 0.045;
        scene.Path(
            Polyline(
                At(0, 0.7),
                At(0.33, 0.3),
                At(0.66, 0.7),
                At(1, 0.3)),
            null,
            new Outline(color, scene.Points(1.4)),
            "Companion.Mimo.Mouth.Wavy",
            join: PenLineJoin.Miter);

        Point At(double x, double y) => new(
            center.X + (x - 0.5) * width * size,
            center.Y + (y - 0.5) * height * size);
    }

    private static Geometry Polyline(params Point[] points)
    {
        var geometry = new PathGeometry(
            [new PathFigure(points[0], [new PolyLineSegment(points[1..], isStroked: true)], closed: false)]);
        geometry.Freeze();
        return geometry;
    }
}
