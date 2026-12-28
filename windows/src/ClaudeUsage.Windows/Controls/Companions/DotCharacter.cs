using System.Windows;
using ClaudeUsage.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A small screen with pixels floating around it.</summary>
internal static class DotCharacter
{
    private static readonly Color BodyColor = CompanionPaint.Rgb(0.42, 0.28, 0.82);

    public static void Draw(CompanionScene scene)
    {
        Pixel(scene, "TopLeft", new Point(19, 29), 11, scene.Key.Palette.State, 1);
        Pixel(scene, "Right", new Point(81, 42), 8.5, CompanionPaint.Rgb(0.26, 0.88, 0.70), -1);
        Pixel(scene, "BottomLeft", new Point(23, 74), 7.5, CompanionPaint.WithOpacity(BodyColor, 0.78), -1);

        var body = new Rect(22.5, 21, 55, 58);
        scene.RoundedRectangle(
            body,
            10,
            CompanionPaint.Gradient(
                BodyColor,
                CompanionPaint.Rgb(0.17, 0.65, 0.74),
                default,
                new Point(body.Width, body.Height)),
            new Outline(CompanionPaint.White(0.34), scene.Points(0.8)),
            "Companion.Dot.Body");
        scene.RoundedRectangle(
            new Rect(29, 29.5, 42, 27),
            5.5,
            CompanionPaint.Fill(0.045, 0.07, 0.12),
            id: "Companion.Dot.Screen");
        CompanionFace.Draw(scene, new Point(50, 43), 78, scene.State);

        scene.Capsule(new Rect(36.5, 69, 10, 2), scene.State);
        scene.Capsule(new Rect(50, 69, 6, 2), CompanionPaint.White(0.72));
        scene.Capsule(new Rect(59.5, 69, 4, 2), CompanionPaint.White(0.42));
        CompanionGlyphs.DrawStatus(scene);
    }

    private static void Pixel(
        CompanionScene scene,
        string name,
        Point center,
        double side,
        Color color,
        int direction)
    {
        var pixel = scene.Pixel(
            CompanionScene.Around(center, side, side),
            scene.AtLeast(1, side * 0.18),
            CompanionPaint.Fill(color),
            $"Companion.Dot.Pixel.{name}");
        scene.Lift(pixel, pose => pose.VerticalOffset * direction);
    }
}
