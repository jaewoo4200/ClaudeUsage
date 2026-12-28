using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>A small robot. Its left limbs show the usage level, its chest light the pressure.</summary>
internal static class MimoCharacter
{
    private const double LimbTop = 38.5;
    private const double LegTop = 66.5;
    private static readonly Rect Screen = new(28.5, 30.5, 43, 25);
    private static readonly Color ScreenColor = CompanionPaint.Rgb(0.055, 0.071, 0.11);

    public static void Draw(CompanionScene scene)
    {
        var level = scene.Key.Palette.Level;
        var secondary = scene.Key.Palette.AccentSecondary;
        Leg(scene, "Left", 38, level, -1, pose => pose.LeftLegAngle);
        Leg(scene, "Right", 62, secondary, 1, pose => pose.RightLegAngle);
        Arm(scene, "Left", 23, level, pose => pose.LeftPartAngle, MimoLoopPart.LeftArm);
        Arm(scene, "Right", 77, secondary, pose => pose.RightPartAngle, MimoLoopPart.RightArm);
        Shell(scene, level, secondary);
        CompanionFace.Draw(scene, new Point(50, 43), CompanionScene.Side, scene.State);
        if (scene.Mood == PetMood.Focused)
        {
            MimoLaptop.Draw(scene, level, secondary);
        }
        else
        {
            Light(scene);
        }

        CompanionGlyphs.DrawStatus(scene);
    }

    private static void Leg(
        CompanionScene scene,
        string side,
        double pivot,
        Color color,
        int footDirection,
        Func<CompanionPose, double> angle)
    {
        var group = scene.Group(
            () =>
            {
                scene.Capsule(
                    new Rect(pivot - 4.75, LegTop, 9.5, 15),
                    CompanionPaint.Fill(CompanionPaint.WithOpacity(color, 0.94)),
                    LimbOutline(scene),
                    $"Companion.Mimo.Leg.{side}");
                scene.Capsule(
                    new Rect(pivot - 7 + 2.5 * footDirection, LegTop + 13.2, 14, 7),
                    CompanionPaint.Fill(color),
                    id: $"Companion.Mimo.Foot.{side}");
            },
            $"Companion.Mimo.LegGroup.{side}");
        scene.Rotate(group, Fraction(pivot, LegTop), angle, MimoLoopPart.Legs);
    }

    private static void Arm(
        CompanionScene scene,
        string side,
        double pivot,
        Color color,
        Func<CompanionPose, double> angle,
        MimoLoopPart loop)
    {
        var group = scene.Group(
            () =>
            {
                scene.Capsule(
                    new Rect(pivot - 4.75, LimbTop, 9.5, 22),
                    CompanionPaint.Fill(CompanionPaint.WithOpacity(color, 0.94)),
                    LimbOutline(scene),
                    $"Companion.Mimo.Arm.{side}");
                scene.Circle(
                    new Point(pivot, LimbTop + 25),
                    11,
                    CompanionPaint.Fill(color),
                    id: $"Companion.Mimo.Hand.{side}");
            },
            $"Companion.Mimo.ArmGroup.{side}");
        scene.Rotate(group, Fraction(pivot, LimbTop), angle, loop);
    }

    private static void Shell(CompanionScene scene, Color level, Color secondary)
    {
        scene.Capsule(
            new Rect(15.75, 34, 10.5, 25),
            CompanionPaint.Fill(CompanionPaint.WithOpacity(level, 0.7)),
            id: "Companion.Mimo.Earpiece.Left");
        scene.Capsule(
            new Rect(73.75, 34, 10.5, 25),
            CompanionPaint.Fill(CompanionPaint.WithOpacity(secondary, 0.7)),
            id: "Companion.Mimo.Earpiece.Right");
        var body = new Rect(22, 21.5, 56, 58);
        scene.RoundedRectangle(
            body,
            18,
            CompanionPaint.Gradient(
                scene.Key.Palette.BodyStart,
                scene.Key.Palette.BodyEnd,
                default,
                new Point(body.Width, body.Height)),
            new Outline(CompanionPaint.White(0.28), scene.AtLeast(0.8, 1.4)),
            "Companion.Mimo.Body");
        scene.RoundedRectangle(Screen, 10, CompanionPaint.Fill(ScreenColor), id: "Companion.Mimo.Screen");
    }

    private static void Light(CompanionScene scene)
    {
        const double diameter = 7.5;
        var center = new Point(50, 70.5);
        var fraction = Math.Clamp(scene.Key.Pressure / 100, 0.08, 1);
        var light = scene.Group(
            () =>
            {
                scene.Circle(center, diameter, CompanionPaint.White(0.92));
                scene.Path(
                    CompanionGeometry.Arc(center, diameter / 2, fraction),
                    null,
                    new Outline(scene.State, scene.AtLeast(1, 2.2)),
                    cap: PenLineCap.Flat);
            },
            "Companion.Mimo.Status");
        scene.Pulse(light, center);
    }

    private static Outline LimbOutline(CompanionScene scene) =>
        new(CompanionPaint.White(0.2), scene.Points(0.7));

    private static Point Fraction(double x, double y) =>
        new(x / CompanionScene.Side, y / CompanionScene.Side);
}
