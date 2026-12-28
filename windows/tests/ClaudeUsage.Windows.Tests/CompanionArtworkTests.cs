using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;
using static ClaudeUsage.Windows.Tests.CompanionTestHost;

namespace ClaudeUsage.Windows.Tests;

public sealed class CompanionArtworkTests
{
    private const double LineupTime = 0.84;
    private const int LineupRadius = 108;

    private static readonly CompanionKind[] Characters =
        [.. Enum.GetValues<CompanionKind>().Where(kind => kind != CompanionKind.Codex)];

    // The order, moods and usage of docs/assets/companion-lineup.png.
    private static readonly PetMood[] LineupMoods =
    [
        PetMood.Focused, PetMood.Focused, PetMood.Tired,
        PetMood.Calm, PetMood.Focused, PetMood.Refreshed,
        PetMood.Refreshed, PetMood.Focused, PetMood.Sleepy,
    ];

    [Fact]
    public void CharactersMatchTheMacPicture()
    {
        WpfTestHost.Run(() =>
        {
            var expected = Picture.From(new BitmapImage(new Uri(
                RepositoryFile("docs", "assets", "companion-lineup.png"))));

            var actual = Render(Lineup());

            Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
            foreach (var kind in Characters)
            {
                var index = (int)kind;
                var difference = expected.Difference(
                    actual,
                    210 + 364 * (index % 3),
                    150 + 340 * (index / 3),
                    LineupRadius);

                // The Mac picture holds a keyboard that its offscreen renderer drew in the wrong place.
                var limit = kind == CompanionKind.Mimo ? 0.03 : 0.012;
                Assert.True(difference < limit, $"{kind} differs by {difference:0.0000}");
            }
        });
    }

    [Fact]
    public void MimoMovesInsideTheSameBoundsInEveryThemeAndMood()
    {
        WpfTestHost.Run(() =>
        {
            var themes = Themes();
            Assert.Contains(ThemeKind.Hybrid, themes);
            foreach (var theme in themes)
            {
                var resources = Theme(theme);
                foreach (var mood in Enum.GetValues<PetMood>())
                {
                    var avatar = Avatar(CompanionKind.Mimo, mood);
                    avatar.Resources = resources;
                    var first = Render(avatar);

                    CompanionMotionPlayer.Show(ArtworkOf(avatar), 0.46);
                    var second = Render(avatar);

                    Assert.Equal((first.Width, first.Height), (second.Width, second.Height));
                    Assert.False(first.Pixels.SequenceEqual(second.Pixels), $"{theme} {mood} must move");
                }
            }
        });
    }

    [Fact]
    public void EveryCharacterFillsItsMiddleInEveryMood()
    {
        WpfTestHost.Run(() =>
        {
            var resources = Theme();
            foreach (var kind in Characters)
            {
                foreach (var mood in Enum.GetValues<PetMood>())
                {
                    var avatar = Avatar(kind, mood);
                    avatar.Resources = resources;

                    var picture = Render(avatar);

                    Assert.True(
                        picture.AlphaAt(picture.Width / 2, (int)(picture.Height * 0.4)) > 100,
                        $"{kind} {mood} has no body");
                }
            }
        });
    }

    [Fact]
    public void MoodsLookDifferentForEveryCharacter()
    {
        WpfTestHost.Run(() =>
        {
            var resources = Theme();
            foreach (var kind in Characters)
            {
                var pictures = Enum.GetValues<PetMood>().Select(mood =>
                {
                    var avatar = Avatar(kind, mood);
                    avatar.Resources = resources;
                    return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                        Render(avatar).Pixels));
                });

                Assert.Equal(6, pictures.Distinct().Count());
            }
        });
    }

    [Fact]
    public void UnchangedInputsReuseTheDrawingAndAThemeChangeReplacesIt()
    {
        WpfTestHost.Run(() =>
        {
            var avatar = Avatar(CompanionKind.Mimo, PetMood.Focused);
            avatar.Resources = Theme(ThemeKind.Hybrid);
            Layout(avatar);
            var arm = Part(avatar, "Companion.Mimo.ArmGroup.Left");

            for (var update = 0; update < 60; update++)
            {
                avatar.Mood = PetMood.Calm;
                avatar.Mood = PetMood.Focused;
                avatar.Pressure = 58;
                Layout(avatar);
            }

            Assert.Equal(1, avatar.ArtworkRevision);
            Assert.Same(arm, Part(avatar, "Companion.Mimo.ArmGroup.Left"));

            avatar.Resources = Theme(ThemeKind.Toss);
            Layout(avatar);

            Assert.Equal(2, avatar.ArtworkRevision);
            Assert.NotSame(arm, Part(avatar, "Companion.Mimo.ArmGroup.Left"));
        });
    }

    [Fact]
    public void TheCharacterLetsTheMouseThrough()
    {
        WpfTestHost.Run(() =>
        {
            var avatar = Avatar(CompanionKind.Mimo, PetMood.Focused);
            Layout(avatar);

            Assert.Null(avatar.InputHitTest(new System.Windows.Point(48, 48)));
        });
    }

    [Fact]
    public void PressureOnlyRedrawsCharactersThatShowIt()
    {
        WpfTestHost.Run(() =>
        {
            foreach (var kind in Characters)
            {
                var avatar = Avatar(kind, PetMood.Calm);
                avatar.Pressure = 20;
                Layout(avatar);

                avatar.Pressure = 21;
                Layout(avatar);

                var showsPressure = kind is CompanionKind.Mimo or CompanionKind.Pico;
                Assert.Equal(showsPressure ? 2 : 1, avatar.ArtworkRevision);
            }
        });
    }

    [Theory]
    [InlineData(30, 32)]
    [InlineData(40, 42.2)]
    [InlineData(58, 61.19)]
    [InlineData(66, 69.63)]
    [InlineData(78, 82.29)]
    public void TheRingIsCentredOnTheEdgeOfTheAvatar(double size, double outerDiameter)
    {
        WpfTestHost.Run(() =>
        {
            var ring = new CompanionRing
            {
                Width = size,
                Height = size,
                Track = Brushes.Gray,
                Progress = Brushes.Green,
                Pressure = 100,
            };
            Layout(ring);

            var drawn = VisualTreeHelper.GetDrawing(ring).Bounds;

            Assert.Equal(outerDiameter, drawn.Width, 0.02);
            Assert.Equal(outerDiameter, drawn.Height, 0.02);
            Assert.Equal((size - outerDiameter) / 2, drawn.Left, 0.02);
        });
    }

    [Theory]
    [InlineData(0, 0.04)]
    [InlineData(4, 0.04)]
    [InlineData(37, 0.37)]
    [InlineData(100, 1)]
    [InlineData(140, 1)]
    public void TheRingIsNeverEmptyAndNeverMoreThanFull(double pressure, double fraction) =>
        Assert.Equal(fraction, CompanionRing.Fraction(pressure), 5);

    private static CompanionAvatar Avatar(CompanionKind kind, PetMood mood) =>
        new(Motion(), Screen()) { Companion = kind, Mood = mood, Pressure = 58, AvatarSize = 96 };

    private static Canvas Lineup()
    {
        var canvas = new Canvas
        {
            Width = 574,
            Height = 538,
            Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
            Resources = Theme(ThemeKind.Hybrid),
        };
        foreach (var kind in Characters)
        {
            var mood = LineupMoods[(int)kind];
            var avatar = new CompanionAvatar(Motion(), Screen())
            {
                Companion = kind,
                Mood = mood,
                Pressure = LineupPressure(mood),
                AvatarSize = 96,
            };
            Canvas.SetLeft(avatar, 57 + 182 * ((int)kind % 3));
            Canvas.SetTop(avatar, 27 + 170 * ((int)kind / 3));
            canvas.Children.Add(avatar);
        }

        Layout(canvas);
        foreach (var avatar in canvas.Children.OfType<CompanionAvatar>())
        {
            CompanionMotionPlayer.Show(ArtworkOf(avatar), LineupTime);
        }

        return canvas;
    }

    private static double LineupPressure(PetMood mood) => mood switch
    {
        PetMood.Calm => 25,
        PetMood.Focused => 60,
        PetMood.Sleepy => 80,
        PetMood.Tired => 95,
        PetMood.Refreshed => 12,
        _ => 0,
    };
}
