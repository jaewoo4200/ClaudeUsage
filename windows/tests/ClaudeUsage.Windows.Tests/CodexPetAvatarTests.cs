using System.Windows.Automation.Peers;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Companions;
using static ClaudeUsage.Windows.Tests.CompanionTestHost;

namespace ClaudeUsage.Windows.Tests;

public sealed class CodexPetAvatarTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 24, 1, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheSelectedPetReplacesTheCharacterAndNamesItself()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource();
            var avatar = Avatar(source);

            Layout(avatar);

            var pet = Assert.IsType<CodexPetSprite>(avatar.Pet);
            Assert.True(pet.HasPet);
            Assert.Null(avatar.Artwork);
            Assert.Equal("Fixture Pet", pet.ToolTip);
        });
    }

    [Fact]
    public void WithoutAPetAPawExplainsWhatToDo()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource();
            source.Choose(null);
            var avatar = Avatar(source);
            avatar.Resources = Theme();

            var picture = Render(avatar);

            var pet = Assert.IsType<CodexPetSprite>(avatar.Pet);
            Assert.False(pet.HasPet);
            Assert.StartsWith("Select a pet in Codex on this PC.", Assert.IsType<string>(pet.ToolTip));
            Assert.Equal(pet.ToolTip, UIElementAutomationPeer.CreatePeerForElement(avatar).GetHelpText());
            Assert.Contains(PawPixels(picture), alpha => alpha > 200);
        });
    }

    [Fact]
    public void AnAppWithoutAPetSourceShowsThePaw()
    {
        WpfTestHost.Run(() =>
        {
            var avatar = Avatar(source: null);

            Layout(avatar);

            Assert.False(avatar.Pet!.HasPet);
        });
    }

    [Fact]
    public void AnotherChoiceInCodexAppearsWithoutAnythingElseChanging()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource();
            source.Choose(null);
            var avatar = Avatar(source);
            avatar.Resources = Theme();
            Layout(avatar);

            source.Choose("Another Pet");

            Assert.True(avatar.Pet!.HasPet);
            Assert.Equal("Another Pet", avatar.Pet.ToolTip);
        });
    }

    [Fact]
    public void AMovingPetFollowsTheClockAndTheMood()
    {
        WpfTestHost.Run(() =>
        {
            var clock = new ManualTimeProvider(Start);
            var source = new FakeCodexPetSource();
            var avatar = Avatar(source, clock);
            avatar.Mood = PetMood.Focused;
            var window = Open(avatar);
            Assert.True(avatar.Pet!.IsAnimating);

            var before = avatar.Pet.CurrentFrame;
            clock.Advance(TimeSpan.FromSeconds(0.32));
            Assert.True(WaitUntil(() => !ReferenceEquals(before, avatar.Pet.CurrentFrame)));

            Assert.Equal(PetMood.Focused, source.Requests[^1].Mood);
            Assert.Equal(
                CompanionClock.SecondsSinceReference(clock.GetUtcNow()),
                source.Requests[^1].Time.TotalSeconds,
                0.0001);

            avatar.Mood = PetMood.Tired;
            Pump();
            Assert.Equal(PetMood.Tired, source.Requests[^1].Mood);
            window.Close();
        });
    }

    [Fact]
    public void AStillPetShowsItsFirstFrameButKeepsFollowingTheChoice()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource();
            var avatar = Avatar(source);
            avatar.AnimationMode = MimoAnimationMode.Still;
            var window = Open(avatar);

            Assert.False(avatar.Pet!.IsAnimating);
            Assert.True(avatar.Pet.IsRefreshing);
            Assert.Same(source.FrameAt(0), avatar.Pet.CurrentFrame);
            Assert.All(source.Requests, request => Assert.Equal(TimeSpan.Zero, request.Time));
            window.Close();
        });
    }

    [Fact]
    public void ASettingsTileLooksForThePetOnlyOnce()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource();
            var avatar = Avatar(source);
            avatar.AnimationMode = MimoAnimationMode.Still;
            avatar.ReducedMotion = true;
            var window = Open(avatar);

            Assert.Equal(1, source.RefreshCount);
            Assert.False(avatar.Pet!.IsRefreshing);
            window.Close();
        });
    }

    [Fact]
    public void AHiddenPetNeitherMovesNorLooksForAnother()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource();
            var avatar = Avatar(source);
            var window = Open(avatar);
            Assert.True(avatar.Pet!.IsRefreshing);

            window.Hide();
            Pump();

            Assert.False(avatar.Pet.IsAnimating);
            Assert.False(avatar.Pet.IsRefreshing);
            window.Close();
        });
    }

    [Fact]
    public void AFailedRefreshKeepsTheLastPet()
    {
        WpfTestHost.Run(() =>
        {
            var source = new FakeCodexPetSource { RefreshFailure = new System.IO.IOException("fixture") };
            var avatar = Avatar(source);

            var window = Open(avatar);

            Assert.Equal(1, source.RefreshCount);
            Assert.True(avatar.Pet!.HasPet);
            window.Close();
        });
    }

    [Fact]
    public void ChoosingAnotherCompanionRemovesThePet()
    {
        WpfTestHost.Run(() =>
        {
            var avatar = Avatar(new FakeCodexPetSource());
            Layout(avatar);

            avatar.Companion = CompanionKind.Pico;
            Layout(avatar);

            Assert.Null(avatar.Pet);
            Assert.Equal(CompanionKind.Pico, avatar.Artwork!.Key.Kind);
        });
    }

    private static CompanionAvatar Avatar(FakeCodexPetSource? source, TimeProvider? time = null) =>
        new(Motion(), Screen(), time)
        {
            Companion = CompanionKind.Codex,
            AvatarSize = 96,
            CodexPetSource = source,
        };

    // The middle 40 percent of the picture, inside the ring.
    private static IEnumerable<byte> PawPixels(Picture picture) =>
        from y in Enumerable.Range((int)(picture.Height * 0.3), (int)(picture.Height * 0.4))
        from x in Enumerable.Range((int)(picture.Width * 0.3), (int)(picture.Width * 0.4))
        select picture.AlphaAt(x, y);
}
