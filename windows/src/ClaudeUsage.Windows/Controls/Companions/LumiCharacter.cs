using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A desk lamp that nods and lights up while there is work.</summary>
internal static class LumiCharacter
{
    private static readonly Geometry Shade = Geometry.Parse("M 40,17 L 60,17 L 75,53 L 25,53 Z");

    public static void Draw(CompanionScene scene)
    {
        if (scene.Mood is PetMood.Focused or PetMood.Refreshed)
        {
            scene.Polygon(
                CompanionPaint.Fill(1, 0.82, 0.30, 0.16),
                "Companion.Lumi.Beam",
                new Point(21, 31),
                new Point(79, 31),
                new Point(50, 89));
        }

        scene.Capsule(new Rect(46.25, 40, 7.5, 38), CompanionPaint.Fill(0.20, 0.43, 0.62));
        scene.Capsule(
            new Rect(28.5, 73, 43, 10),
            CompanionPaint.Fill(0.12, 0.23, 0.31),
            new Outline(CompanionPaint.White(0.32), scene.Points(0.7)),
            "Companion.Lumi.Base");
        var shade = scene.Group(() => DrawShade(scene), "Companion.Lumi.ShadeGroup");
        scene.Rotate(shade, new Point(0.5, 0.53), pose => pose.HeadAngle);
        scene.Fade(shade, pose => pose.EffectOpacity);
        CompanionGlyphs.DrawStatus(scene);
    }

    private static void DrawShade(CompanionScene scene)
    {
        scene.Path(
            Shade,
            CompanionPaint.Vertical(CompanionPaint.Rgb(1, 0.82, 0.28), CompanionPaint.Rgb(1, 0.55, 0.18), 17, 53),
            new Outline(CompanionPaint.White(0.38), scene.Points(0.8)),
            "Companion.Lumi.Shade",
            join: PenLineJoin.Miter);
        scene.RoundedRectangle(
            new Rect(36.5, 31, 27, 13),
            4.5,
            CompanionPaint.Fill(0.08, 0.12, 0.16),
            id: "Companion.Lumi.Screen");
        CompanionFace.Draw(scene, new Point(50, 37.5), 62, scene.State);
    }
}
