namespace ClaudeUsage.Core.Models;

/// <summary>The sine waves every companion moves on, at a moment given in seconds.</summary>
public readonly record struct CompanionWaves(
    double Slow,
    double Quick,
    double Glance,
    double Pulse,
    double GlyphOpacity)
{
    public const double SlowFrequency = 1.35;
    public const double QuickFrequency = 3.4;
    public const double GlanceFrequency = 0.85;
    public const double PulseFrequency = 1.7;
    public const double GlyphFrequency = 1.6;
    public const double TapFrequency = 7.2;

    public static CompanionWaves At(double seconds) => new(
        Math.Sin(seconds * SlowFrequency),
        Math.Sin(seconds * QuickFrequency),
        Math.Sin(seconds * GlanceFrequency),
        0.94 + Math.Abs(Math.Sin(seconds * PulseFrequency)) * 0.08,
        0.55 + Math.Abs(Math.Sin(seconds * GlyphFrequency)) * 0.35);
}

public static class CompanionBlink
{
    public const double Period = 4.4;
    public const double ClosedScale = 0.16;
    private const double ClosesAt = 4.12;

    /// <summary>1 with open eyes, less while they are shut.</summary>
    public static double ScaleAt(double seconds) => seconds % Period > ClosesAt ? ClosedScale : 1;
}

/// <summary>
/// Where every moving part of a companion is. Angles are clockwise degrees. Distances are parts of
/// the avatar size, except <see cref="VerticalOffset"/>, which is in hundredths of it.
/// </summary>
public readonly record struct CompanionPose(
    double LeftPartAngle = 0,
    double RightPartAngle = 0,
    double HeadAngle = 0,
    double LeftLegAngle = 0,
    double RightLegAngle = 0,
    double TailAngle = 0,
    double VerticalOffset = 0,
    double EffectOpacity = 1,
    double EyeShift = 0,
    double BlinkScale = 1,
    double Pulse = 1,
    double GlyphOpacity = 1,
    double HandTap = 0);

public static class CompanionPoseResolver
{
    private const double TapDistance = 0.012;

    /// <summary>
    /// The pose at a time in seconds. Nothing is random, so two surfaces that show the same moment
    /// show the same pose. Time zero is the still pose.
    /// </summary>
    public static CompanionPose Resolve(CompanionKind kind, PetMood mood, double seconds)
    {
        var waves = CompanionWaves.At(seconds);
        var pose = kind switch
        {
            CompanionKind.Mimo => Mimo(mood, waves, CompanionBlink.ScaleAt(seconds)),
            CompanionKind.Lumi => Lumi(mood, waves),
            CompanionKind.Kumo => Kumo(mood, waves),
            CompanionKind.Dot => new CompanionPose(
                VerticalOffset: mood == PetMood.Focused ? waves.Quick * 3.5 : waves.Slow * 1.5),
            CompanionKind.Navi => new CompanionPose(VerticalOffset: waves.Slow * 4.5),
            CompanionKind.Bori => Bori(mood, waves),
            CompanionKind.Muru => new CompanionPose(HeadAngle: IsWorn(mood) ? 8 : waves.Slow * 2),
            CompanionKind.Tori => Tori(mood, waves),
            CompanionKind.Pico => Pico(mood, waves),
            CompanionKind.Codex => new CompanionPose(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
        return (kind == CompanionKind.Mimo ? pose : WithSharedFace(pose, kind, mood, waves, seconds)) with
        {
            GlyphOpacity = waves.GlyphOpacity,
            HandTap = Math.Sin(seconds * CompanionWaves.TapFrequency) * TapDistance,
        };
    }

    private static bool IsBusy(PetMood mood) => mood is PetMood.Focused or PetMood.Refreshed;

    private static bool IsWorn(PetMood mood) => mood is PetMood.Sleepy or PetMood.Tired;

    private static CompanionPose WithSharedFace(
        CompanionPose pose,
        CompanionKind kind,
        PetMood mood,
        CompanionWaves waves,
        double seconds)
    {
        var reach = kind switch
        {
            CompanionKind.Dot => 0.019,
            CompanionKind.Bori or CompanionKind.Muru or CompanionKind.Tori => 0.016,
            _ => 0.018,
        };
        return pose with
        {
            EyeShift = waves.Glance * reach,
            Pulse = waves.Pulse,
            BlinkScale = mood switch
            {
                PetMood.Sleepy => 0.38,
                PetMood.Tired => 1,
                _ => CompanionBlink.ScaleAt(seconds),
            },
        };
    }

    private static CompanionPose Mimo(PetMood mood, CompanionWaves waves, double blink)
    {
        var (slow, quick, glance, pulse, _) = waves;
        return mood switch
        {
            PetMood.Waiting => MimoPose(17 + slow * 5, quick * 7, glance * 0.028, blink, pulse),
            PetMood.Calm => MimoPose(16 + slow * 4, slow * 2, glance * 0.022, blink, pulse),
            PetMood.Focused => MimoPose(22 + quick * 7, quick * 3, quick * 0.026, Math.Max(0.7, blink), pulse),
            PetMood.Sleepy => MimoPose(24 + slow * 4, 8, 0, 0.42, 0.94),
            PetMood.Tired => MimoPose(34 + slow * 5, 12, 0, 1, 0.9),
            PetMood.Refreshed => MimoPose(16 + slow * 4, -4 + quick * 6, glance * 0.03, blink, pulse) with
            {
                RightPartAngle = -132 + quick * 24,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(mood), mood, null),
        };
    }

    // Mimo's limbs mirror each other in every mood but refreshed, where the right arm waves.
    private static CompanionPose MimoPose(double arm, double leg, double eyeShift, double blink, double pulse) =>
        new(
            LeftPartAngle: arm,
            RightPartAngle: -arm,
            LeftLegAngle: leg,
            RightLegAngle: -leg,
            EyeShift: eyeShift,
            BlinkScale: blink,
            Pulse: pulse);

    private static CompanionPose Lumi(PetMood mood, CompanionWaves waves) => new(
        HeadAngle: mood switch
        {
            PetMood.Focused => -8 + waves.Quick * 3,
            PetMood.Sleepy => 10,
            PetMood.Tired => 18,
            PetMood.Refreshed => -4 + waves.Quick * 8,
            _ => -2 + waves.Slow * 3,
        },
        EffectOpacity: mood == PetMood.Tired ? 0.52 + Math.Abs(waves.Quick) * 0.38 : 1);

    private static CompanionPose Kumo(PetMood mood, CompanionWaves waves) => new(
        HeadAngle: mood == PetMood.Refreshed ? waves.Quick * 8 : 0,
        VerticalOffset: mood == PetMood.Sleepy ? waves.Slow * 1.5 : 0);

    private static CompanionPose Bori(PetMood mood, CompanionWaves waves) => new(
        HeadAngle: mood == PetMood.Tired ? 9 : waves.Slow * 2.5,
        TailAngle: IsBusy(mood) ? -48 + waves.Quick * 14 : IsWorn(mood) ? -18 : -42 + waves.Slow * 7);

    private static CompanionPose Tori(PetMood mood, CompanionWaves waves)
    {
        var flap = IsBusy(mood) ? 22 + waves.Quick * 30 : IsWorn(mood) ? 8 : 18 + waves.Slow * 8;
        return new CompanionPose(LeftPartAngle: -flap, RightPartAngle: flap);
    }

    private static CompanionPose Pico(PetMood mood, CompanionWaves waves)
    {
        var droop = IsWorn(mood) ? 18 : waves.Slow * 3;
        return new CompanionPose(LeftPartAngle: -droop, RightPartAngle: droop, TailAngle: 42 + waves.Slow * 7);
    }
}
