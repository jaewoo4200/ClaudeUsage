using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A cloud. The weather below it takes the place of the status symbol.</summary>
internal static class KumoCharacter
{
    private const double SunRadius = 9;
    private const double RayStart = 13.2;
    private const double RayEnd = 16.4;
    private const int RayCount = 8;
    private static readonly Point SunCenter = new(72, 30);

    public static void Draw(CompanionScene scene)
    {
        if (scene.Mood == PetMood.Refreshed)
        {
            var sun = scene.Group(() => DrawSun(scene), "Companion.Kumo.SunGroup");
            scene.Rotate(
                sun,
                new Point(SunCenter.X / CompanionScene.Side, SunCenter.Y / CompanionScene.Side),
                pose => pose.HeadAngle);
        }

        scene.Group(() => DrawCloud(scene), "Companion.Kumo.CloudGroup");
        DrawWeather(scene);
    }

    private static void DrawSun(CompanionScene scene)
    {
        var color = CompanionPaint.Fill(1, 0.72, 0.18);
        var rays = new GeometryGroup();
        foreach (var index in Enumerable.Range(0, RayCount))
        {
            var angle = index * 2 * Math.PI / RayCount;
            var direction = new Vector(Math.Cos(angle), Math.Sin(angle));
            rays.Children.Add(new LineGeometry(SunCenter + direction * RayStart, SunCenter + direction * RayEnd));
        }

        rays.Freeze();
        scene.Path(rays, null, new Outline(color, 3.2));
        scene.Circle(SunCenter, SunRadius * 2, color, id: "Companion.Kumo.Sun");
    }

    private static void DrawCloud(CompanionScene scene)
    {
        var isTired = scene.Mood == PetMood.Tired;
        var top = isTired ? CompanionPaint.Rgb(0.38, 0.43, 0.50) : CompanionPaint.Rgb(0.78, 0.91, 0.98);
        var bottom = isTired || scene.Mood == PetMood.Sleepy
            ? CompanionPaint.Rgb(0.48, 0.58, 0.68)
            : CompanionPaint.Rgb(0.42, 0.76, 0.93);
        var fill = CompanionPaint.Fill(top);

        // Every part casts its own shadow, so the parts stay visible where they overlap.
        Glow(scene.Capsule(new Rect(19, 39, 62, 34), CompanionPaint.Vertical(top, bottom, 0, 34)));
        Glow(scene.Circle(new Point(32, 43), 33, fill));
        Glow(scene.Circle(new Point(50, 38), 42, fill));
        Glow(scene.Circle(new Point(70, 46), 30, fill));
        CompanionFace.Draw(scene, new Point(50, 54), 78, CompanionPaint.Fill(0.08, 0.25, 0.36));

        void Glow(UIElement part) =>
            CompanionScene.Shadow(part, scene.Key.Palette.State, opacity: 0.18, radius: 4);
    }

    private static void DrawWeather(CompanionScene scene)
    {
        switch (scene.Mood)
        {
            case PetMood.Focused:
                var center = new Point(50, 81);
                var bolt = scene.Path(
                    CompanionGlyphs.At(CompanionGlyph.Bolt, center, 1.714),
                    CompanionPaint.Fill(1, 0.74, 0.12),
                    id: "Companion.Kumo.Bolt");
                scene.Pulse(bolt, center);
                break;
            case PetMood.Sleepy:
                Drop(scene, 0, new Point(41, 81));
                Drop(scene, 1, new Point(59, 84));
                break;
            case PetMood.Tired:
                Streak(scene, 0, 38.25, 74.5);
                Streak(scene, 1, 48.75, 77.5);
                Streak(scene, 2, 59.25, 74.5);
                break;
            case PetMood.Refreshed:
                scene.Path(
                    CompanionGlyphs.At(CompanionGlyph.Sparkles, new Point(23, 74), 1.333),
                    scene.State,
                    id: "Companion.Kumo.WeatherSparkle");
                break;
        }
    }

    private static void Drop(CompanionScene scene, int index, Point center) => scene.Lift(
        scene.Path(
            CompanionGlyphs.At(CompanionGlyph.Drop, center, 0.95),
            CompanionPaint.Fill(0.20, 0.62, 0.90),
            id: $"Companion.Kumo.Raindrop.{index}"),
        pose => pose.VerticalOffset);

    private static void Streak(CompanionScene scene, int index, double left, double top) => scene.Capsule(
        new Rect(left, top, 2.5, 15),
        CompanionPaint.Fill(0.20, 0.58, 0.88),
        id: $"Companion.Kumo.Raindrop.{index}");
}
