using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class SettingsCompanionPreviewTests
{
    [Fact]
    public void ThePreviewForwardsLiveStateWithoutChangingItsFrame() => WpfTestHost.Run(() =>
    {
        var preview = new SettingsCompanionPreview
        {
            Width = 40,
            Height = 40,
            AvatarSize = 40,
            FrameSize = 40,
            Companion = CompanionKind.Pico,
            Mood = PetMood.Tired,
            Pressure = 91,
            AnimationMode = MimoAnimationMode.Lively,
            ReducedMotion = false,
        };
        using var host = new WpfTestHost(new AppSettings { Language = AppLanguage.English }, preview);
        host.Show();

        var control = Assert.Single(WpfTestHost.Descendants<CompanionControl>(preview));
        Assert.Equal(new System.Windows.Size(40, 40), preview.DesiredSize);
        Assert.Equal((40d, CompanionKind.Pico, PetMood.Tired), (control.AvatarSize, control.Companion, control.Mood));
        Assert.Equal((91d, MimoAnimationMode.Lively, false), (control.Pressure, control.AnimationMode, control.ReducedMotion));

        preview.Pressure = 47;
        preview.Mood = PetMood.Focused;
        host.Settle();
        Assert.Equal((47d, PetMood.Focused), (control.Pressure, control.Mood));
    });

    [Theory]
    [InlineData(30, 30)]
    [InlineData(58, 58)]
    [InlineData(66, 66)]
    [InlineData(78, 78)]
    [InlineData(10, 30)]
    public void ACompanionHasTheAvatarSizesOfEverySurface(double requested, double expected) => WpfTestHost.Run(() =>
        Assert.Equal(expected, new CompanionControl { AvatarSize = requested }.AvatarSize));
}
