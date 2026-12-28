using System.Windows;
using ClaudeUsage.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A robot cat with a battery that shows the unused part of the busiest limit.</summary>
internal static class PicoCharacter
{
    private const double SmallestCharge = 0.08;
    private const double FullChargeWidth = 20;
    private static readonly Color Pink = CompanionPaint.Rgb(0.96, 0.36, 0.52);

    public static void Draw(CompanionScene scene)
    {
        var tail = scene.Capsule(
            new Rect(74.5, 44, 9, 38),
            CompanionPaint.Fill(CompanionPaint.WithOpacity(Pink, 0.86)),
            id: "Companion.Pico.Tail");
        scene.Rotate(tail, new Point(0.5, 1), pose => pose.TailAngle);
        scene.RoundedRectangle(
            new Rect(26, 31, 48, 52),
            13,
            CompanionPaint.Vertical(Pink, CompanionPaint.Rgb(0.30, 0.24, 0.48), 0, 52),
            new Outline(CompanionPaint.White(0.30), scene.Points(0.8)),
            "Companion.Pico.Body");
        Ear(scene, "Left", 21, pose => pose.LeftPartAngle);
        Ear(scene, "Right", 59, pose => pose.RightPartAngle);
        scene.RoundedRectangle(
            new Rect(32, 31.5, 36, 23),
            5.5,
            CompanionPaint.Fill(0.045, 0.06, 0.11),
            id: "Companion.Pico.Screen");
        CompanionFace.Draw(scene, new Point(50, 43), 70, scene.State);
        Battery(scene);
        CompanionGlyphs.DrawStatus(scene);
    }

    private static void Ear(
        CompanionScene scene,
        string side,
        double left,
        Func<CompanionPose, double> angle)
    {
        var ear = scene.Group(
            new Rect(left, 10.5, 20, 25),
            () =>
            {
                scene.Polygon(CompanionPaint.Fill(Pink), null, new Point(10, 0), new Point(20, 25), new Point(0, 25));
                scene.Polygon(
                    CompanionPaint.White(0.45),
                    $"Companion.Pico.EarInner.{side}",
                    new Point(10, 10.5),
                    new Point(14.5, 22.5),
                    new Point(5.5, 22.5));
            },
            $"Companion.Pico.Ear.{side}");
        scene.Rotate(ear, new Point(0.5, 0.5), angle);
    }

    private static void Battery(CompanionScene scene)
    {
        var charge = Math.Clamp(1 - scene.Key.Pressure / 100, SmallestCharge, 1);
        scene.RoundedRectangle(
            new Rect(39, 65.75, 22, 8.5),
            1.8,
            null,
            new Outline(CompanionPaint.White(0.72), scene.AtLeast(0.8, 1.3)),
            "Companion.Pico.BatteryTrack");
        scene.RoundedRectangle(
            new Rect(40.2, 67.25, FullChargeWidth * charge, 5.5),
            1.2,
            scene.State,
            id: "Companion.Pico.BatteryFill");
    }
}
