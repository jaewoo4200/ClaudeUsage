using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;
using Microsoft.Win32;
using static ClaudeUsage.Windows.Tests.CompanionTestHost;

namespace ClaudeUsage.Windows.Tests;

public sealed class CompanionMotionTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 24, 1, 0, 0, TimeSpan.Zero);

    [Fact]
    public void VisibleMimoMovesItsHandsEyesAndArmsButNotItsBody()
    {
        InWindow(() => Avatar(CompanionKind.Mimo), (avatar, _) =>
        {
            Assert.True(avatar.IsPlaying);
            Assert.True(IsMoving(avatar, "Companion.Mimo.LaptopHand.Left"));
            Assert.True(IsMoving(avatar, "Companion.Mimo.ArmGroup.Left"));
            Assert.True(IsMoving(avatar, "Companion.Face.Eyes"));
            Assert.False(IsMoving(avatar, "Companion.Mimo.Body"));
        });
    }

    [Fact]
    public void MimoChangesItsPoseWithoutAnyUpdate()
    {
        InWindow(() => Avatar(CompanionKind.Mimo), (avatar, _) =>
        {
            var before = Values(avatar);

            Assert.True(WaitUntil(() => !Values(avatar).SequenceEqual(before)));
        });
    }

    [Theory]
    [InlineData(MimoAnimationMode.Automatic, 24)]
    [InlineData(MimoAnimationMode.Lively, 30)]
    public void MimoLoopsAskForTheMacFrameRates(MimoAnimationMode mode, int framesPerSecond)
    {
        WpfTestHost.Run(() =>
        {
            var loop = MimoLoops.Create(MimoLoopPart.LeftArm, PetMood.Focused, pose => pose.LeftPartAngle);

            var animation = CompanionMotionPlayer.Animate(Assert.IsType<MimoLoop>(loop), mode);

            Assert.Equal(framesPerSecond, Timeline.GetDesiredFrameRate(animation));
            Assert.Equal(RepeatBehavior.Forever, animation.RepeatBehavior);
        });
    }

    [Fact]
    public void AStoppedCharacterRestsInTheStillPoseAndKeepsItsDrawing()
    {
        InWindow(() => Avatar(CompanionKind.Mimo), (avatar, _) =>
        {
            avatar.IsMotionAllowed = false;

            Assert.False(avatar.IsPlaying);
            Assert.False(IsAnythingMoving(avatar));
            Assert.Equal(StillValues(avatar), Values(avatar));

            avatar.IsMotionAllowed = true;

            Assert.True(IsAnythingMoving(avatar));
            Assert.Equal(1, avatar.ArtworkRevision);
        });
    }

    [Fact]
    public void StillAndReducedMotionStopEveryCharacter()
    {
        foreach (var kind in new[] { CompanionKind.Mimo, CompanionKind.Tori })
        {
            InWindow(() => Avatar(kind), (avatar, _) =>
            {
                avatar.AnimationMode = MimoAnimationMode.Still;
                Assert.False(avatar.IsPlaying);

                avatar.AnimationMode = MimoAnimationMode.Lively;
                Assert.True(avatar.IsPlaying);

                avatar.ReducedMotion = true;
                Assert.False(avatar.IsPlaying);
                Assert.False(IsAnythingMoving(avatar));
            });
        }
    }

    [Fact]
    public void TheWindowsAnimationSettingStopsTheCharacter()
    {
        WpfTestHost.Run(() =>
        {
            var isEnabled = true;
            var settings = new SystemMotionSettings(() => isEnabled, Dispatcher.CurrentDispatcher);
            var avatar = new CompanionAvatar(settings, Screen()) { Mood = PetMood.Focused };
            var window = Open(avatar);
            Assert.True(avatar.IsPlaying);

            isEnabled = false;
            settings.ProcessSystemParametersChange(nameof(SystemParameters.ClientAreaAnimation));
            Pump();

            Assert.False(avatar.IsPlaying);
            window.Close();
        });
    }

    [Fact]
    public void AHiddenAncestorOrAClosedWindowStopsTheCharacter()
    {
        InWindow(() => Avatar(CompanionKind.Mimo), (avatar, window) =>
        {
            window.Content = null;
            Pump();
            Assert.False(avatar.IsPlaying);

            window.Content = avatar;
            Pump();
            Assert.True(avatar.IsPlaying);

            window.Hide();
            Pump();
            Assert.False(avatar.IsPlaying);

            window.Show();
            Pump();
            Assert.True(avatar.IsPlaying);

            window.WindowState = WindowState.Minimized;
            Pump();
            Assert.False(avatar.IsPlaying);

            window.WindowState = WindowState.Normal;
            Pump();
            Assert.True(avatar.IsPlaying);
            Assert.Equal(1, avatar.ArtworkRevision);

            window.Close();
            Pump();
            Assert.False(avatar.IsPlaying);
        });
    }

    [Fact]
    public void ADesktopNobodyCanSeeStopsTheCharacter()
    {
        var screen = Screen();
        InWindow(() => Avatar(CompanionKind.Kumo, screen), (avatar, _) =>
        {
            AssertStops(() => screen.OnSessionSwitch(SessionSwitchReason.SessionLock));
            AssertPlays(() => screen.OnSessionSwitch(SessionSwitchReason.SessionUnlock));
            AssertStops(() => screen.OnSessionSwitch(SessionSwitchReason.RemoteDisconnect));
            AssertPlays(() => screen.OnSessionSwitch(SessionSwitchReason.ConsoleConnect));
            AssertStops(() => screen.OnPowerModeChanged(PowerModes.Suspend));
            AssertPlays(() => screen.OnPowerModeChanged(PowerModes.Resume));
            AssertStops(() => screen.OnDisplayStateChanged(0));
            AssertPlays(() => screen.OnDisplayStateChanged(1));

            void AssertStops(Action change)
            {
                change();
                Pump();
                Assert.False(avatar.IsPlaying);
            }

            void AssertPlays(Action change)
            {
                change();
                Pump();
                Assert.True(avatar.IsPlaying);
            }
        });
    }

    [Fact]
    public void AWindowOnAnotherVirtualDesktopStopsTheCharacter()
    {
        var isCloaked = false;
        var screen = new ScreenState(_ => isCloaked);
        InWindow(() => Avatar(CompanionKind.Mimo, screen), (avatar, _) =>
        {
            isCloaked = true;
            screen.OnWindowCloakChanged();
            Assert.False(avatar.IsPlaying);

            isCloaked = false;
            screen.OnWindowCloakChanged();
            Assert.True(avatar.IsPlaying);
        });
    }

    [Fact]
    public void AnAvatarOutsideAWindowDoesNotMove()
    {
        WpfTestHost.Run(() =>
        {
            var avatar = Avatar(CompanionKind.Mimo);
            Layout(avatar);

            Assert.False(avatar.IsPlaying);
            Assert.Equal(StillValues(avatar), Values(avatar));
        });
    }

    [Fact]
    public void OtherCharactersStepToThePoseOfTheCurrentInterval()
    {
        var clock = new ManualTimeProvider(Start);
        InWindow(() => Avatar(CompanionKind.Tori, time: clock), (avatar, _) =>
        {
            clock.Advance(TimeSpan.FromSeconds(3));
            avatar.Player.ShowNextPose();

            // The value itself is the goal of the step, whatever the animation shows on the way.
            var interval = MimoAnimationMode.Automatic.UpdateInterval(PetMood.Focused)!.Value;
            var pose = CompanionPoseResolver.Resolve(
                CompanionKind.Tori,
                PetMood.Focused,
                CompanionClock.PoseTime(clock.GetUtcNow(), interval));
            Assert.All(ArtworkOf(avatar).Channels, channel => Assert.Equal(
                channel.Value(pose),
                (double)((DependencyObject)channel.Target).ReadLocalValue(channel.Property),
                9));
            Assert.True(IsAnythingMoving(avatar));
        });
    }

    [Fact]
    public void AClosedWindowDoesNotKeepItsAvatarAlive()
    {
        WpfTestHost.Run(() =>
        {
            var screen = Screen();
            var motion = Motion();
            var source = new FakeCodexPetSource();
            var avatar = OpenAndClose(motion, screen, source);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.False(avatar.TryGetTarget(out _));
            GC.KeepAlive(screen);
            GC.KeepAlive(motion);
            GC.KeepAlive(source);
        });
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference<CompanionAvatar> OpenAndClose(
        SystemMotionSettings motion,
        ScreenState screen,
        ICodexPetSource source)
    {
        var avatar = new CompanionAvatar(motion, screen)
        {
            Companion = CompanionKind.Codex,
            CodexPetSource = source,
        };
        var window = Open(avatar);
        window.Content = null;
        Pump();
        window.Close();
        Pump();
        return new WeakReference<CompanionAvatar>(avatar);
    }

    private static CompanionAvatar Avatar(
        CompanionKind kind,
        ScreenState? screen = null,
        TimeProvider? time = null) => new(Motion(), screen ?? Screen(), time)
        {
            Companion = kind,
            Mood = PetMood.Focused,
            Pressure = 58,
            AvatarSize = 96,
        };

    private static double[] Values(CompanionAvatar avatar) =>
    [
        .. ArtworkOf(avatar).Channels.Select(channel =>
            (double)((DependencyObject)channel.Target).GetValue(channel.Property)),
    ];

    private static double[] StillValues(CompanionAvatar avatar)
    {
        var pose = CompanionPoseResolver.Resolve(avatar.Companion, avatar.Mood, 0);
        return [.. ArtworkOf(avatar).Channels.Select(channel => channel.Value(pose))];
    }

    private static void InWindow(Func<CompanionAvatar> create, Action<CompanionAvatar, Window> act) =>
        WpfTestHost.Run(() =>
        {
            var avatar = create();
            var window = Open(avatar);
            try
            {
                act(avatar, window);
            }
            finally
            {
                window.Close();
            }
        });
}
