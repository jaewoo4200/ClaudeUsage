using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A fox that puts on glasses to work.</summary>
internal static class BoriCharacter
{
    private const double EarAngle = 8;
    private static readonly Color Orange = CompanionPaint.Rgb(0.96, 0.45, 0.13);
    private static readonly Color Cream = CompanionPaint.Rgb(1, 0.88, 0.65);

    public static void Draw(CompanionScene scene)
    {
        var tail = scene.Group(
            new Rect(68, 32, 18, 52),
            () =>
            {
                scene.Capsule(new Rect(0, 0, 18, 52), CompanionPaint.Fill(Orange));
                scene.Capsule(new Rect(0, 35, 18, 17), CompanionPaint.Fill(Cream), id: "Companion.Bori.TailTip");
            },
            "Companion.Bori.Tail");
        scene.Rotate(tail, new Point(0.5, 1), pose => pose.TailAngle);

        scene.RoundedRectangle(
            new Rect(30.5, 46, 39, 40),
            14,
            CompanionPaint.Fill(CompanionPaint.WithOpacity(Orange, 0.92)),
            id: "Companion.Bori.Body");
        var head = scene.Group(() => DrawHead(scene), "Companion.Bori.HeadGroup");
        scene.Rotate(head, new Point(0.5, 0.42), pose => pose.HeadAngle);

        if (scene.Mood == PetMood.Focused)
        {
            scene.RoundedRectangle(
                new Rect(30, 69, 40, 16),
                2.5,
                CompanionPaint.Fill(0.08, 0.11, 0.16),
                id: "Companion.Bori.Laptop");
            scene.Circle(new Point(50, 77), 5, scene.State, id: "Companion.Bori.LaptopStatus");
        }

        CompanionGlyphs.DrawStatus(scene);
    }

    private static void DrawHead(CompanionScene scene)
    {
        Ear(scene, "Left", 29.5, -EarAngle);
        Ear(scene, "Right", 70.5, EarAngle);
        scene.RoundedRectangle(
            new Rect(24, 21, 52, 42),
            17,
            CompanionPaint.Vertical(Orange, CompanionPaint.Rgb(0.82, 0.25, 0.09), 0, 42),
            new Outline(CompanionPaint.White(0.28), scene.Points(0.8)),
            "Companion.Bori.Head");
        scene.Capsule(new Rect(37.5, 43, 25, 14), CompanionPaint.Fill(Cream), id: "Companion.Bori.Muzzle");
        CompanionFace.Draw(scene, new Point(50, 40.5), 70, CompanionPaint.Fill(0.16, 0.09, 0.07));
        if (scene.Mood == PetMood.Focused)
        {
            Glasses(scene);
        }
    }

    private static void Glasses(CompanionScene scene)
    {
        const double y = 37.5;
        var frame = new Outline(scene.State, scene.AtLeast(1, 1.8));
        scene.Circle(new Point(40.25, y), 14, null, frame, "Companion.Bori.Glasses.Left");
        scene.Circle(new Point(59.75, y), 14, null, frame, "Companion.Bori.Glasses.Right");
        scene.Capsule(CompanionScene.Around(new Point(50, y), 6.5, 1.8), scene.State);
    }

    private static void Ear(CompanionScene scene, string side, double x, double angle)
    {
        var ear = scene.Group(
            new Rect(x - 11, 7, 22, 28),
            () =>
            {
                scene.Polygon(CompanionPaint.Fill(Orange), null, new Point(11, 0), new Point(22, 28), new Point(0, 28));
                scene.Polygon(
                    CompanionPaint.Fill(CompanionPaint.WithOpacity(Cream, 0.85)),
                    $"Companion.Bori.EarInner.{side}",
                    new Point(11, 11.5),
                    new Point(16, 25.5),
                    new Point(6, 25.5));
            },
            $"Companion.Bori.Ear.{side}");
        ear.RenderTransformOrigin = new Point(0.5, 0.5);
        ear.RenderTransform = new RotateTransform(angle);
    }
}
