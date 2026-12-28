using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;
using static ClaudeUsage.Windows.Tests.CompanionTestHost;

namespace ClaudeUsage.Windows.Tests;

public sealed class CompanionLayoutTests
{
    private const double CompactWidth = 204;
    private const double CardPadding = 10;

    public static TheoryData<AppLanguage> Languages => [AppLanguage.Korean, AppLanguage.English];

    [Theory]
    [MemberData(nameof(Languages))]
    public void TheCompactCardKeepsTheMacSizeForEveryMessage(AppLanguage language)
    {
        WpfTestHost.Run(() =>
        {
            var resources = Theme(ThemeKind.Daangn, language);
            foreach (var mood in Enum.GetValues<PetMood>())
            {
                foreach (var message in Messages(mood, language))
                {
                    var control = Control(CompanionPresentationMode.Compact, mood, message, language);
                    control.Width = CompactWidth;
                    var card = new Border
                    {
                        Child = control,
                        Padding = new Thickness(CardPadding),
                        Resources = resources,
                    };

                    Layout(card);

                    Assert.Equal(CompactWidth + 2 * CardPadding, card.ActualWidth, 1.0);
                    Assert.True(card.ActualHeight <= 90, $"{mood} is {card.ActualHeight} high: {message}");
                    Assert.True(IsWhole(control.MessageText), $"{mood} is cut: {message}");
                }
            }
        });
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void TheWideLayoutStaysAsHighAsItsAvatar(AppLanguage language)
    {
        WpfTestHost.Run(() =>
        {
            var resources = Theme(ThemeKind.Daangn, language);
            foreach (var mood in Enum.GetValues<PetMood>())
            {
                foreach (var message in Messages(mood, language))
                {
                    var control = Control(CompanionPresentationMode.Wide, mood, message, language);
                    control.AvatarSize = 78;
                    control.Width = 212;
                    control.Resources = resources;

                    Layout(control);

                    Assert.Equal(78, control.ActualHeight, 0.5);
                    Assert.True(IsWhole(control.MessageText), $"{mood} is cut: {message}");
                }
            }
        });
    }

    [Theory]
    [InlineData(CompanionPresentationMode.Summary, 12, 60, 20)]
    [InlineData(CompanionPresentationMode.Compact, 9, 34, 13)]
    [InlineData(CompanionPresentationMode.Wide, 10, 30, 13)]
    public void EachLayoutUsesTheMacSpacingAndSparkline(
        CompanionPresentationMode mode,
        double avatarGap,
        double sparklineWidth,
        double sparklineHeight)
    {
        WpfTestHost.Run(() =>
        {
            var control = Control(mode, PetMood.Calm, "Calm", AppLanguage.English);
            control.Width = 298;
            control.Resources = Theme();

            Layout(control);

            Assert.Equal(
                control.AvatarSize + avatarGap,
                control.NameText.TranslatePoint(default, control).X,
                0.01);
            Assert.Equal(new Size(sparklineWidth, sparklineHeight), control.Sparkline.RenderSize);
            Assert.Equal(298, control.Sparkline.TranslatePoint(new Point(sparklineWidth, 0), control).X, 0.01);
        });
    }

    [Fact]
    public void TheSummaryDetailRowNeedsNoRoomForAMissingSparkline()
    {
        WpfTestHost.Run(() =>
        {
            var with = Control(CompanionPresentationMode.Summary, PetMood.Calm, "Calm", AppLanguage.English);
            var without = Control(CompanionPresentationMode.Summary, PetMood.Calm, "Calm", AppLanguage.English);
            without.TrendPoints = [30];
            foreach (var control in new[] { with, without })
            {
                control.Resources = Theme();
                Layout(control, 298);
            }

            Assert.Equal(20, with.DetailRow.ActualHeight, 0.01);
            Assert.True(without.DetailRow.ActualHeight < 16);
            Assert.Equal(Visibility.Collapsed, without.Sparkline.Visibility);
        });
    }

    [Fact]
    public void TheBadgeIsACapsuleInTheColourOfTheMood()
    {
        WpfTestHost.Run(() =>
        {
            var control = Control(CompanionPresentationMode.Summary, PetMood.Tired, "Tired", AppLanguage.English);
            control.Resources = Theme();
            Layout(control, 298);

            var state = Assert.IsType<SolidColorBrush>(control.StateBrush);
            var background = Assert.IsType<SolidColorBrush>(control.MoodBadge.Background);
            Assert.Same(state, control.MoodText.Foreground);
            Assert.Equal(Math.Round(255 * 0.12), background.Color.A, 1.0);
            Assert.Equal((state.Color.R, state.Color.G, state.Color.B),
                (background.Color.R, background.Color.G, background.Color.B));
            Assert.Equal(control.MoodBadge.ActualHeight / 2, control.MoodBadge.CornerRadius.TopLeft, 0.01);
        });
    }

    [Fact]
    public void NothingAroundTheAvatarClipsItsRing()
    {
        WpfTestHost.Run(() =>
        {
            var preview = new SettingsCompanionPreview { Resources = Theme() };
            var control = Control(CompanionPresentationMode.Compact, PetMood.Calm, "Calm", AppLanguage.English);
            control.Resources = Theme();
            foreach (var host in new FrameworkElement[] { preview, control })
            {
                Layout(host, 212);
                var avatar = Descendants(host).OfType<CompanionAvatar>().First();
                for (DependencyObject? current = avatar; current is UIElement element && current != host;
                     current = VisualTreeHelper.GetParent(current))
                {
                    Assert.False(element.ClipToBounds, element.GetType().Name);
                    Assert.Null(VisualTreeHelper.GetClip(element));
                }

                Assert.False(host.ClipToBounds, host.GetType().Name);
            }
        });
    }

    [Fact]
    public void TheSparklineSpreadsItsPointsAndKeepsAQuietHourFlat()
    {
        var size = new Size(60, 20);

        // A rise of 8 fills four fifths of the height.
        Assert.Equal(
            [new Point(0, 18), new Point(60, 2)],
            Rounded(CompanionSparkline.Layout([20, 28], size)));

        // A rise of 2 counts as a quarter of that.
        Assert.Equal(
            [new Point(0, 18), new Point(30, 14), new Point(60, 18)],
            Rounded(CompanionSparkline.Layout([20, 22, 20], size)));
        Assert.Empty(CompanionSparkline.Layout([20], size));
    }

    [Fact]
    public void DetailTextShrinksToItsLimitBeforeItIsCut()
    {
        WpfTestHost.Run(() =>
        {
            var text = new Border { Width = 100, Height = 10 };
            var fit = new ShrinkToFit { MinimumScale = 0.78, Child = text };

            Layout(fit, 90);
            Assert.Equal(0.9, text.RenderTransform.Value.M11, 0.001);

            Layout(fit, 50);
            Assert.Equal(0.78, text.RenderTransform.Value.M11, 0.001);

            Layout(fit, 200);
            Assert.Equal(1, text.RenderTransform.Value.M11, 0.001);
        });
    }

    [Fact]
    public void AWidgetReadsItsCompanionAsOneSentence()
    {
        WpfTestHost.Run(() =>
        {
            var control = Control(
                CompanionPresentationMode.Compact, PetMood.Calm, "Working at an easy pace", AppLanguage.English);
            Layout(control, CompactWidth);

            var peer = UIElementAutomationPeer.CreatePeerForElement(control);

            Assert.Equal("Mimo, Calm, Working at an easy pace", peer.GetName());
            Assert.True(peer.GetChildren() is null or { Count: 0 });
        });
    }

    [Fact]
    public void TheAvatarIsNamedAfterItsCompanionAndMood()
    {
        WpfTestHost.Run(() =>
        {
            var avatar = new CompanionAvatar(Motion(), Screen())
            {
                Companion = CompanionKind.Pico,
                Mood = PetMood.Tired,
                Resources = Theme(language: AppLanguage.Korean),
            };
            Layout(avatar);

            var peer = UIElementAutomationPeer.CreatePeerForElement(avatar);

            Assert.Equal("Pico, 지침", peer.GetName());
            Assert.Equal(AutomationControlType.Image, peer.GetAutomationControlType());
            Assert.True(peer.GetChildren() is null or { Count: 0 });
        });
    }

    private static CompanionControl Control(
        CompanionPresentationMode mode,
        PetMood mood,
        string message,
        AppLanguage language) => new(Motion(), Screen())
        {
            Companion = CompanionKind.Mimo,
            Mood = mood,
            Pressure = 15,
            PresentationMode = mode,
            AvatarSize = 66,
            MoodTitle = L10n.T(CompanionText.TitleKey(mood), language),
            BubbleText = message,
            DetailText = L10n.Format("pet_recent_rate_short_format", language, 3.5),
            TrendPoints = [10, 15],
        };

    private static IEnumerable<string> Messages(PetMood mood, AppLanguage language) =>
        Enumerable.Range(0, 3).Select(turn => L10n.T(
            CompanionText.MessageKey(mood, DateTimeOffset.FromUnixTimeSeconds(1_800_000_000 + 300 * turn)),
            language));

    // Text that ends in an ellipsis would need more lines than it has.
    private static bool IsWhole(TextBlock text)
    {
        var free = new TextBlock
        {
            Text = text.Text,
            FontFamily = text.FontFamily,
            FontSize = text.FontSize,
            FontWeight = text.FontWeight,
            LineHeight = text.LineHeight,
            LineStackingStrategy = text.LineStackingStrategy,
            TextWrapping = TextWrapping.Wrap,
        };
        free.Measure(new Size(text.ActualWidth, double.PositiveInfinity));
        return free.DesiredSize.Height <= text.ActualHeight + 0.01;
    }

    private static Point[] Rounded(IEnumerable<Point> points) =>
        [.. points.Select(point => new Point(Math.Round(point.X, 6), Math.Round(point.Y, 6)))];
}
