using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A mushroom that reads, and sprouts after a reset.</summary>
internal static class MuruCharacter
{
    private const double LeafAngle = 32;

    private static readonly Geometry Cap = Geometry.Parse(
        "M 17,49 C 22.28,11 77.72,11 83,49 C 68.48,42.16 31.52,42.16 17,49 Z");

    public static void Draw(CompanionScene scene)
    {
        scene.Capsule(
            new Rect(34.5, 38, 31, 50),
            CompanionPaint.Fill(0.94, 0.82, 0.62),
            new Outline(CompanionPaint.White(0.34), scene.Points(0.8)),
            "Companion.Muru.Body");
        CompanionFace.Draw(scene, new Point(50, 60), 68, CompanionPaint.Fill(0.20, 0.13, 0.10));
        var cap = scene.Group(() => DrawCap(scene), "Companion.Muru.CapGroup");
        scene.Rotate(cap, new Point(0.5, 0.49), pose => pose.HeadAngle);

        if (scene.Mood == PetMood.Refreshed)
        {
            Leaf(scene, "Left", 43, -LeafAngle);
            Leaf(scene, "Right", 57, LeafAngle);
        }
        else if (scene.Mood == PetMood.Focused)
        {
            scene.Path(
                CompanionGlyphs.At(CompanionGlyph.Book, new Point(77, 72)),
                scene.State,
                id: "Companion.Muru.Book");
        }

        CompanionGlyphs.DrawStatus(scene);
    }

    private static void DrawCap(CompanionScene scene)
    {
        var color = scene.Mood == PetMood.Tired
            ? CompanionPaint.Rgb(0.62, 0.20, 0.20)
            : CompanionPaint.Rgb(0.90, 0.28, 0.28);
        scene.Path(
            Cap,
            CompanionPaint.Vertical(
                color,
                CompanionPaint.WithOpacity(color, 0.78),
                Cap.Bounds.Top,
                Cap.Bounds.Bottom),
            new Outline(CompanionPaint.White(0.34), scene.Points(0.8)),
            "Companion.Muru.Cap",
            join: PenLineJoin.Miter);
        scene.Circle(new Point(34, 27), 9, CompanionPaint.White(0.82), id: "Companion.Muru.CapSpot.Left");
        scene.Circle(new Point(64, 31), 7, CompanionPaint.White(0.68), id: "Companion.Muru.CapSpot.Right");
        scene.Circle(new Point(50, 21), 5.5, CompanionPaint.White(0.72), id: "Companion.Muru.CapSpot.Center");
    }

    private static void Leaf(CompanionScene scene, string side, double x, double angle) => scene.Path(
        CompanionGlyphs.At(CompanionGlyph.Leaf, new Point(x, 13), mirrored: true, degrees: angle),
        CompanionPaint.Fill(0.24, 0.72, 0.36),
        id: $"Companion.Muru.Leaf.{side}");
}
