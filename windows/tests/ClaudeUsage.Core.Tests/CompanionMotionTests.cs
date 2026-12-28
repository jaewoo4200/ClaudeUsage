using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class CompanionMotionTests
{
    [Theory]
    [InlineData(1, 0.975723, -0.255541, 0.751280, 1.019333, 0.899851)]
    [InlineData(0.46, 0.581849, 0.999977, 0.381113, 0.996376, 0.784965)]
    [InlineData(0, 0, 0, 0, 0.94, 0.55)]
    public void WavesFollowTheMacFrequencies(
        double seconds,
        double slow,
        double quick,
        double glance,
        double pulse,
        double glyphOpacity)
    {
        var waves = CompanionWaves.At(seconds);

        Assert.Equal(slow, waves.Slow, tolerance: 0.00001);
        Assert.Equal(quick, waves.Quick, tolerance: 0.00001);
        Assert.Equal(glance, waves.Glance, tolerance: 0.00001);
        Assert.Equal(pulse, waves.Pulse, tolerance: 0.00001);
        Assert.Equal(glyphOpacity, waves.GlyphOpacity, tolerance: 0.00001);
    }

    [Theory]
    [InlineData(4.0, 1)]
    [InlineData(4.12, 1)]
    [InlineData(4.2, 0.16)]
    [InlineData(4.4, 1)]
    [InlineData(8.6, 0.16)]
    public void EyesShutForTheLastPartOfEveryBlinkPeriod(double seconds, double expected) =>
        Assert.Equal(expected, CompanionBlink.ScaleAt(seconds));

    [Fact]
    public void MimoPosesMatchTheMacFormulasAfterOneSecond()
    {
        var focused = CompanionPoseResolver.Resolve(CompanionKind.Mimo, PetMood.Focused, 1);
        Assert.Equal(20.2112, focused.LeftPartAngle, 3);
        Assert.Equal(-20.2112, focused.RightPartAngle, 3);
        Assert.Equal(-0.7666, focused.LeftLegAngle, 3);
        Assert.Equal(0.7666, focused.RightLegAngle, 3);
        Assert.Equal(-0.00664, focused.EyeShift, 4);
        Assert.Equal(1.019333, focused.Pulse, tolerance: 0.00001);

        var refreshed = CompanionPoseResolver.Resolve(CompanionKind.Mimo, PetMood.Refreshed, 1);
        Assert.Equal(19.9029, refreshed.LeftPartAngle, 3);
        Assert.Equal(-138.1330, refreshed.RightPartAngle, 3);
        Assert.Equal(-5.5332, refreshed.LeftLegAngle, 3);
        Assert.Equal(5.5332, refreshed.RightLegAngle, 3);
        Assert.Equal(0.02254, refreshed.EyeShift, 4);

        var sleepy = CompanionPoseResolver.Resolve(CompanionKind.Mimo, PetMood.Sleepy, 1);
        Assert.Equal(27.9029, sleepy.LeftPartAngle, 3);
        Assert.Equal(8, sleepy.LeftLegAngle);
        Assert.Equal(0, sleepy.EyeShift);
        Assert.Equal(0.42, sleepy.BlinkScale);
        Assert.Equal(0.94, sleepy.Pulse);
    }

    [Fact]
    public void MimoKeepsItsEyesHalfOpenWhileFocusedAndOpenWhileTired()
    {
        const double duringBlink = 4.2;

        Assert.Equal(0.7, CompanionPoseResolver.Resolve(CompanionKind.Mimo, PetMood.Focused, duringBlink).BlinkScale);
        Assert.Equal(0.16, CompanionPoseResolver.Resolve(CompanionKind.Mimo, PetMood.Calm, duringBlink).BlinkScale);
        Assert.Equal(1, CompanionPoseResolver.Resolve(CompanionKind.Mimo, PetMood.Tired, duringBlink).BlinkScale);
        Assert.Equal(0.16, CompanionPoseResolver.Resolve(CompanionKind.Dot, PetMood.Focused, duringBlink).BlinkScale);
        Assert.Equal(0.38, CompanionPoseResolver.Resolve(CompanionKind.Dot, PetMood.Sleepy, duringBlink).BlinkScale);
        Assert.Equal(1, CompanionPoseResolver.Resolve(CompanionKind.Dot, PetMood.Tired, duringBlink).BlinkScale);
    }

    [Fact]
    public void OtherCompanionsMatchTheMacFormulasAfterOneSecond()
    {
        Assert.Equal(-8.7666, Pose(CompanionKind.Lumi, PetMood.Focused).HeadAngle, 3);
        Assert.Equal(0.52 + 0.255541 * 0.38, Pose(CompanionKind.Lumi, PetMood.Tired).EffectOpacity, tolerance: 0.00001);
        Assert.Equal(0.255541 * -8, Pose(CompanionKind.Kumo, PetMood.Refreshed).HeadAngle, 4);
        Assert.Equal(0.975723 * 1.5, Pose(CompanionKind.Kumo, PetMood.Sleepy).VerticalOffset, tolerance: 0.00001);
        Assert.Equal(0.255541 * -3.5, Pose(CompanionKind.Dot, PetMood.Focused).VerticalOffset, tolerance: 0.00001);
        Assert.Equal(4.3908, Pose(CompanionKind.Navi, PetMood.Calm).VerticalOffset, 3);
        Assert.Equal(-51.5776, Pose(CompanionKind.Bori, PetMood.Focused).TailAngle, 3);
        Assert.Equal(0.975723 * 2, Pose(CompanionKind.Muru, PetMood.Calm).HeadAngle, tolerance: 0.00001);
        Assert.Equal(-14.3338, Pose(CompanionKind.Tori, PetMood.Focused).LeftPartAngle, 3);
        Assert.Equal(14.3338, Pose(CompanionKind.Tori, PetMood.Focused).RightPartAngle, 3);
        Assert.Equal(48.8301, Pose(CompanionKind.Pico, PetMood.Calm).TailAngle, 3);
        Assert.Equal(-0.975723 * 3, Pose(CompanionKind.Pico, PetMood.Calm).LeftPartAngle, tolerance: 0.00001);

        static CompanionPose Pose(CompanionKind kind, PetMood mood) => CompanionPoseResolver.Resolve(kind, mood, 1);
    }

    [Theory]
    [InlineData(CompanionKind.Lumi, 0.018)]
    [InlineData(CompanionKind.Kumo, 0.018)]
    [InlineData(CompanionKind.Dot, 0.019)]
    [InlineData(CompanionKind.Navi, 0.018)]
    [InlineData(CompanionKind.Bori, 0.016)]
    [InlineData(CompanionKind.Muru, 0.016)]
    [InlineData(CompanionKind.Tori, 0.016)]
    [InlineData(CompanionKind.Pico, 0.018)]
    public void EveryOtherCompanionLooksAroundInEveryMood(CompanionKind kind, double reach) =>
        Assert.All(Enum.GetValues<PetMood>(), mood => Assert.Equal(
            0.751280 * reach,
            CompanionPoseResolver.Resolve(kind, mood, 1).EyeShift,
            5));

    [Fact]
    public void PoseTimeIsAWholeNumberOfIntervalsInSeconds()
    {
        var reference = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var interval = TimeSpan.FromSeconds(0.45);

        Assert.Equal(0, CompanionClock.PoseTime(reference.AddSeconds(0.44), interval));
        Assert.Equal(0.45, CompanionClock.PoseTime(reference.AddSeconds(0.46), interval), 9);
        Assert.Equal(0.9, CompanionClock.PoseTime(reference.AddSeconds(1), interval), 9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.44)]
    [InlineData(700_000_000.3)]
    public void EveryTimerTickLandsInTheMiddleOfTheNextStep(double seconds)
    {
        var interval = TimeSpan.FromSeconds(0.45);
        var now = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds);

        var next = now + CompanionClock.UntilNextPose(now, interval);

        Assert.Equal(
            CompanionClock.PoseTime(now, interval) + interval.TotalSeconds,
            CompanionClock.PoseTime(next, interval),
            4);
        var early = next - TimeSpan.FromSeconds(0.2);
        var late = next + TimeSpan.FromSeconds(0.2);
        Assert.Equal(CompanionClock.PoseTime(early, interval), CompanionClock.PoseTime(late, interval), 4);
    }

    [Fact]
    public void MimoLoopsRepeatOnePeriodOfTheWaveOfEachPart()
    {
        AssertPeriod(1.8480, MimoLoopPart.LeftArm, PetMood.Focused, pose => pose.LeftPartAngle);
        AssertPeriod(4.6542, MimoLoopPart.LeftArm, PetMood.Refreshed, pose => pose.LeftPartAngle);
        AssertPeriod(1.8480, MimoLoopPart.RightArm, PetMood.Refreshed, pose => pose.RightPartAngle);
        AssertPeriod(4.6542, MimoLoopPart.RightArm, PetMood.Tired, pose => pose.RightPartAngle);
        AssertPeriod(4.6542, MimoLoopPart.Legs, PetMood.Calm, pose => pose.LeftLegAngle);
        AssertPeriod(1.8480, MimoLoopPart.Legs, PetMood.Waiting, pose => pose.RightLegAngle);
        AssertPeriod(1.8480, MimoLoopPart.Eyes, PetMood.Focused, pose => pose.EyeShift);
        AssertPeriod(7.3920, MimoLoopPart.Eyes, PetMood.Calm, pose => pose.EyeShift);
        AssertPeriod(3.6960, MimoLoopPart.Light, PetMood.Waiting, pose => pose.Pulse);
        AssertPeriod(0.8727, MimoLoopPart.Hands, PetMood.Focused, pose => pose.HandTap);
        AssertPeriod(3.9270, MimoLoopPart.Mark, PetMood.Sleepy, pose => pose.GlyphOpacity);

        static void AssertPeriod(
            double seconds,
            MimoLoopPart part,
            PetMood mood,
            Func<CompanionPose, double> value)
        {
            var loop = MimoLoops.Create(part, mood, value);
            Assert.NotNull(loop);
            Assert.Equal(seconds, loop.Period.TotalSeconds, 3);
            Assert.Equal(65, loop.Keyframes.Count);
            Assert.Equal(loop.Keyframes[0].Value, loop.Keyframes[^1].Value, 9);
        }
    }

    [Theory]
    [InlineData(PetMood.Sleepy)]
    [InlineData(PetMood.Tired)]
    public void WornOutMimoKeepsItsLegsEyesAndLightStill(PetMood mood)
    {
        Assert.Null(MimoLoops.Create(MimoLoopPart.Legs, mood, pose => pose.LeftLegAngle));
        Assert.Null(MimoLoops.Create(MimoLoopPart.Eyes, mood, pose => pose.EyeShift));
        Assert.Null(MimoLoops.Create(MimoLoopPart.Light, mood, pose => pose.Pulse));
        Assert.Null(MimoLoops.Create(MimoLoopPart.Eyelids, mood, pose => pose.BlinkScale));
        Assert.NotNull(MimoLoops.Create(MimoLoopPart.LeftArm, mood, pose => pose.LeftPartAngle));
    }

    [Fact]
    public void MimoBlinksOncePerPeriodAndOnlyHalfWhileFocused()
    {
        var calm = MimoLoops.Create(MimoLoopPart.Eyelids, PetMood.Calm, pose => pose.BlinkScale);
        var focused = MimoLoops.Create(MimoLoopPart.Eyelids, PetMood.Focused, pose => pose.BlinkScale);

        Assert.NotNull(calm);
        Assert.NotNull(focused);
        Assert.Equal(4.4, calm.Period.TotalSeconds, 9);
        Assert.Equal([1, 1, 0.16, 0.16, 1], calm.Keyframes.Select(frame => frame.Value));
        Assert.Equal([0, 0.93, 0.95, 0.98, 1], calm.Keyframes.Select(frame => frame.Fraction));
        Assert.Equal([1, 1, 0.7, 0.7, 1], focused.Keyframes.Select(frame => frame.Value));
    }

    [Fact]
    public void LivelyMimoOnlyRaisesTheFrameRate()
    {
        Assert.Equal(24, MimoLoops.FramesPerSecond(MimoAnimationMode.Automatic));
        Assert.Equal(30, MimoLoops.FramesPerSecond(MimoAnimationMode.Lively));
    }
}
