using System.Text.Json.Serialization;

namespace ClaudeUsage.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<PetMood>))]
public enum PetMood
{
    [JsonStringEnumMemberName("waiting")]
    Waiting,

    [JsonStringEnumMemberName("calm")]
    Calm,

    [JsonStringEnumMemberName("focused")]
    Focused,

    [JsonStringEnumMemberName("sleepy")]
    Sleepy,

    [JsonStringEnumMemberName("tired")]
    Tired,

    [JsonStringEnumMemberName("refreshed")]
    Refreshed,
}

[JsonConverter(typeof(JsonStringEnumConverter<MimoSensitivity>))]
public enum MimoSensitivity
{
    [JsonStringEnumMemberName("responsive")]
    Responsive,

    [JsonStringEnumMemberName("balanced")]
    Balanced,

    [JsonStringEnumMemberName("relaxed")]
    Relaxed,
}

public readonly record struct MoodThresholds(
    double FocusedPressure,
    double FocusedBurnRate,
    double SleepyPressure,
    double SleepyBurnRate,
    double TiredPressure,
    double TiredBurnRate);

public static class MimoSensitivityExtensions
{
    public static MoodThresholds Thresholds(this MimoSensitivity sensitivity) => sensitivity switch
    {
        MimoSensitivity.Responsive => new(35, 8, 70, 22, 90, 40),
        MimoSensitivity.Balanced => new(50, 14, 75, 28, 90, 45),
        MimoSensitivity.Relaxed => new(60, 18, 82, 34, 94, 52),
        _ => throw new ArgumentOutOfRangeException(nameof(sensitivity), sensitivity, null),
    };
}

public static class PetMoodResolver
{
    public static PetMood Resolve(
        UsageHistorySnapshot snapshot,
        UsageTrend? trend = null,
        MimoSensitivity sensitivity = MimoSensitivity.Balanced)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        trend ??= UsageTrend.Empty;

        if (snapshot.Pressure is not { } pressure)
        {
            return PetMood.Waiting;
        }

        if (trend.ResetDetected && pressure < 60)
        {
            return PetMood.Refreshed;
        }

        var thresholds = sensitivity.Thresholds();
        var burnRate = trend.PercentPerHour ?? 0;
        if (pressure >= thresholds.TiredPressure || burnRate >= thresholds.TiredBurnRate)
        {
            return PetMood.Tired;
        }

        if (pressure >= thresholds.SleepyPressure || burnRate >= thresholds.SleepyBurnRate)
        {
            return PetMood.Sleepy;
        }

        if (pressure >= thresholds.FocusedPressure || burnRate >= thresholds.FocusedBurnRate)
        {
            return PetMood.Focused;
        }

        return PetMood.Calm;
    }
}
