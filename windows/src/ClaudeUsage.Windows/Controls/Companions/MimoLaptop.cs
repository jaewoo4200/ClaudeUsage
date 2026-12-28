using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>The laptop Mimo types on. It faces Mimo, so the back of the lid is visible.</summary>
internal static class MimoLaptop
{
    private const int KeyRows = 2;
    private const int KeyColumns = 5;
    private const double KeyWidth = 5;
    private const double KeyGap = 1.8;
    private const double DeckTilt = 54;

    public static void Draw(CompanionScene scene, Color leftHand, Color rightHand)
    {
        Lid(scene);
        Keyboard(scene);
        Hand(scene, "Left", 34, leftHand, pose => pose.HandTap * CompanionScene.Side);
        Hand(scene, "Right", 66, rightHand, pose => -pose.HandTap * CompanionScene.Side);
    }

    private static void Lid(CompanionScene scene)
    {
        var lid = new Rect(23, 58, 54, 25);
        CompanionScene.Shadow(
            scene.RoundedRectangle(
                lid,
                4.5,
                CompanionPaint.Vertical(
                    CompanionPaint.Rgb(0.12, 0.14, 0.20),
                    CompanionPaint.Rgb(0.045, 0.06, 0.11),
                    0,
                    lid.Height),
                new Outline(CompanionPaint.White(0.34), scene.AtLeast(0.7, 1.2)),
                "Companion.Mimo.Laptop.Lid"),
            scene.Key.Palette.State,
            opacity: 0.22,
            radius: 3.5);
        var logo = new Point(50, 70.5);
        scene.Circle(
            logo,
            9.5,
            CompanionPaint.Fill(CompanionPaint.WithOpacity(scene.Key.Palette.State, 0.95)),
            id: "Companion.Mimo.Laptop.Logo");
        scene.Circle(logo, 2.5, CompanionPaint.White(0.9));
    }

    private static void Keyboard(CompanionScene scene)
    {
        var deck = CompanionGeometry.TiltedRectangle(
            new Point(50, 55.5),
            new System.Windows.Size(58, 12),
            2.5,
            DeckTilt);
        scene.Path(
            deck,
            CompanionPaint.Vertical(
                CompanionPaint.Rgb(1, 1, 1, 0.92),
                CompanionPaint.Rgb(1, 1, 1, 0.62),
                deck.Bounds.Top,
                deck.Bounds.Bottom),
            id: "Companion.Mimo.KeyboardDeck");

        var height = scene.AtLeast(1, 1.2);
        var left = 50 - (KeyColumns * KeyWidth + (KeyColumns - 1) * KeyGap) / 2;
        var top = 54.7 - (KeyRows * height + (KeyRows - 1) * KeyGap) / 2;
        for (var row = 0; row < KeyRows; row++)
        {
            for (var column = 0; column < KeyColumns; column++)
            {
                var isAccent = row == 1 && column == 2;
                scene.Capsule(
                    new Rect(left + column * (KeyWidth + KeyGap), top + row * (height + KeyGap), KeyWidth, height),
                    isAccent
                        ? CompanionPaint.Fill(CompanionPaint.WithOpacity(scene.Key.Palette.State, 0.48))
                        : CompanionPaint.Black(0.48),
                    id: $"Companion.Mimo.Keyboard.Key.{row}.{column}");
            }
        }
    }

    private static void Hand(
        CompanionScene scene,
        string side,
        double x,
        Color color,
        Func<CompanionPose, double> tap)
    {
        var hand = scene.Circle(
            new Point(x, 51.5),
            9,
            CompanionPaint.Fill(color),
            new Outline(CompanionPaint.White(0.25), scene.Points(0.6)),
            $"Companion.Mimo.LaptopHand.{side}");
        scene.Lift(hand, tap, MimoLoopPart.Hands);
    }
}
