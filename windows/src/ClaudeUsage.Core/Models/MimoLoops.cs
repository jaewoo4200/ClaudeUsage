namespace ClaudeUsage.Core.Models;

/// <summary>The parts of Mimo that move on their own endless loop.</summary>
public enum MimoLoopPart
{
    LeftArm,
    RightArm,
    Legs,
    Eyes,
    Eyelids,
    Light,
    Hands,
    Mark,
}

public readonly record struct MimoKeyframe(double Fraction, double Value);

public sealed record MimoLoop(TimeSpan Period, IReadOnlyList<MimoKeyframe> Keyframes);

/// <summary>
/// Mimo moves without steps: each part repeats one period of its wave, with straight lines between
/// the sampled poses. The other companions change pose at intervals.
/// </summary>
public static class MimoLoops
{
    private const int SampleCount = 64;
    private const double SmallestRange = 0.0001;

    public static int FramesPerSecond(MimoAnimationMode mode) => mode == MimoAnimationMode.Lively ? 30 : 24;

    /// <summary>Null when the part does not move in this mood.</summary>
    /// <param name="part">Decides the wave.</param>
    /// <param name="mood">Decides the wave and the poses.</param>
    /// <param name="value">Reads the animated value from a pose.</param>
    public static MimoLoop? Create(MimoLoopPart part, PetMood mood, Func<CompanionPose, double> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (part == MimoLoopPart.Eyelids)
        {
            return Blink(mood);
        }

        var period = 2 * Math.PI / Frequency(part, mood);
        var keyframes = Enumerable.Range(0, SampleCount + 1)
            .Select(index => (double)index / SampleCount)
            .Select(fraction => new MimoKeyframe(
                fraction,
                value(CompanionPoseResolver.Resolve(CompanionKind.Mimo, mood, fraction * period))))
            .ToArray();
        var range = keyframes.Max(frame => frame.Value) - keyframes.Min(frame => frame.Value);
        return range > SmallestRange ? new MimoLoop(TimeSpan.FromSeconds(period), keyframes) : null;
    }

    private static double Frequency(MimoLoopPart part, PetMood mood) => part switch
    {
        MimoLoopPart.LeftArm =>
            mood == PetMood.Focused ? CompanionWaves.QuickFrequency : CompanionWaves.SlowFrequency,
        MimoLoopPart.RightArm => mood is PetMood.Focused or PetMood.Refreshed
            ? CompanionWaves.QuickFrequency
            : CompanionWaves.SlowFrequency,
        MimoLoopPart.Legs =>
            mood == PetMood.Calm ? CompanionWaves.SlowFrequency : CompanionWaves.QuickFrequency,
        MimoLoopPart.Eyes =>
            mood == PetMood.Focused ? CompanionWaves.QuickFrequency : CompanionWaves.GlanceFrequency,
        MimoLoopPart.Light => CompanionWaves.PulseFrequency,
        MimoLoopPart.Hands => CompanionWaves.TapFrequency,
        MimoLoopPart.Mark => CompanionWaves.GlyphFrequency,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null),
    };

    private static MimoLoop? Blink(PetMood mood)
    {
        if (mood is PetMood.Sleepy or PetMood.Tired)
        {
            return null;
        }

        var closed = mood == PetMood.Focused ? 0.7 : CompanionBlink.ClosedScale;
        return new MimoLoop(
            TimeSpan.FromSeconds(CompanionBlink.Period),
            [new(0, 1), new(0.93, 1), new(0.95, closed), new(0.98, closed), new(1, 1)]);
    }
}
