using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A satellite with two provider moons.</summary>
internal static class NaviCharacter
{
    public static void Draw(CompanionScene scene)
    {
        var orbit = scene.Oval(
            new Rect(9, 30, 82, 40),
            null,
            new Outline(CompanionPaint.Fill(0.43, 0.50, 0.92, 0.55), scene.AtLeast(1, 1.8)),
            "Companion.Navi.Orbit");
        orbit.RenderTransformOrigin = new Point(0.5, 0.5);
        orbit.RenderTransform = new RotateTransform(-14);

        Moon(scene, "C", 16, CompanionPaint.Rgb(1, 0.43, 0.12), 1);
        Moon(scene, "G", 84, CompanionPaint.Rgb(0.25, 0.48, 1), -1);
        SolarPanel(scene, "Left", 14);
        SolarPanel(scene, "Right", 66);

        scene.Circle(
            new Point(50, 50),
            46,
            CompanionPaint.Gradient(
                CompanionPaint.Rgb(0.24, 0.46, 0.96),
                CompanionPaint.Rgb(0.42, 0.26, 0.80),
                default,
                new Point(46, 46)),
            new Outline(CompanionPaint.White(0.38), scene.Points(0.8)),
            "Companion.Navi.Body");
        scene.RoundedRectangle(
            new Rect(33.5, 38, 33, 19),
            4.5,
            CompanionPaint.Fill(0.035, 0.07, 0.13),
            id: "Companion.Navi.Screen");
        CompanionFace.Draw(scene, new Point(50, 47.5), 66, scene.State);

        if (scene.Mood is PetMood.Focused or PetMood.Refreshed)
        {
            var center = new Point(50, 81);
            var flame = scene.Path(
                CompanionGlyphs.At(CompanionGlyph.Flame, center),
                CompanionPaint.Fill(1, 0.54, 0.12),
                id: "Companion.Navi.Flame");
            scene.Pulse(flame, center, heightOnly: true);
        }

        CompanionGlyphs.DrawStatus(scene);
    }

    private static void Moon(CompanionScene scene, string label, double x, Color color, int direction)
    {
        var center = new Point(x, 50);
        var moon = scene.Group(() =>
        {
            scene.Circle(center, 16, CompanionPaint.Fill(color));
            scene.Label(label, center, 7.5, $"Companion.Navi.Provider.{label}");
        });
        scene.Lift(moon, pose => pose.VerticalOffset * direction);
    }

    private static void SolarPanel(CompanionScene scene, string side, double left)
    {
        const double lineGap = 2.5;
        var lineHeight = scene.Points(0.6);
        var line = new Outline(CompanionPaint.White(0.32), lineHeight);
        var id = $"Companion.Navi.SolarPanel.{side}";
        scene.Group(
            new Rect(left, 37.5, 20, 25),
            () =>
            {
                scene.RoundedRectangle(new Rect(0, 0, 20, 25), 1.8, CompanionPaint.Fill(0.12, 0.24, 0.48));
                for (var index = 0; index < 3; index++)
                {
                    var y = 12.5 + (index - 1) * (lineGap + lineHeight);
                    scene.Line(new Point(2.5, y), new Point(17.5, y), line, $"{id}.Line.{index}");
                }
            },
            id);
    }
}
