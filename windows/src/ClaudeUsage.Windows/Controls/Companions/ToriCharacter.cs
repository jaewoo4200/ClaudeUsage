using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A bird that flaps while busy and sits on its nest when worn out.</summary>
internal static class ToriCharacter
{
    private static readonly Geometry LeftWing = Geometry.Parse(
        "M 35.5,54 C 25,35 10.5,43.36 10.5,73 C 21,69.2 29.5,62.36 35.5,54 Z");

    private static readonly Geometry RightWing = Geometry.Parse(
        "M 64.5,54 C 75,35 89.5,43.36 89.5,73 C 79,69.2 70.5,62.36 64.5,54 Z");

    public static void Draw(CompanionScene scene)
    {
        if (scene.Mood is PetMood.Sleepy or PetMood.Tired)
        {
            Nest(scene);
        }

        Wing(scene, "Left", LeftWing, 0.355, pose => pose.LeftPartAngle);
        Wing(scene, "Right", RightWing, 0.645, pose => pose.RightPartAngle);
        scene.Circle(
            new Point(50, 50),
            50,
            CompanionPaint.Vertical(CompanionPaint.Rgb(0.98, 0.72, 0.16), CompanionPaint.Rgb(0.96, 0.46, 0.12), 0, 50),
            new Outline(CompanionPaint.White(0.32), scene.Points(0.8)),
            "Companion.Tori.Body");
        CompanionFace.Draw(scene, new Point(50, 47), 68, CompanionPaint.Fill(0.15, 0.11, 0.07));
        scene.Polygon(
            CompanionPaint.Fill(0.92, 0.28, 0.08),
            "Companion.Tori.Beak",
            new Point(44.5, 52),
            new Point(55.5, 52),
            new Point(50, 62));
        CompanionGlyphs.DrawStatus(scene);
    }

    private static void Nest(CompanionScene scene)
    {
        const double height = 3.5;
        var color = CompanionPaint.Fill(0.55, 0.34, 0.16, 0.72);
        for (var index = 0; index < 3; index++)
        {
            var width = 52 - index * 6;
            scene.Capsule(
                new Rect(50 - width / 2d, 71.95 + index * (height + 1.8), width, height),
                color,
                id: $"Companion.Tori.Perch.{index}");
        }
    }

    private static void Wing(
        CompanionScene scene,
        string side,
        Geometry shape,
        double pivot,
        Func<CompanionPose, double> angle)
    {
        var wing = scene.Group(
            () => scene.Path(shape, CompanionPaint.Fill(0.24, 0.56, 0.86)),
            $"Companion.Tori.Wing.{side}");
        scene.Rotate(wing, new Point(pivot, 0.54), angle);
    }
}
