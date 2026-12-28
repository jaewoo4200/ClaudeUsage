using System.Text.Json.Serialization;

namespace ClaudeUsage.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<MimoAnimationMode>))]
public enum MimoAnimationMode
{
    [JsonStringEnumMemberName("automatic")]
    Automatic,

    [JsonStringEnumMemberName("lively")]
    Lively,

    [JsonStringEnumMemberName("still")]
    Still,
}

public static class MimoAnimationModeExtensions
{
    public static TimeSpan? UpdateInterval(this MimoAnimationMode mode, PetMood mood) => mode switch
    {
        MimoAnimationMode.Still => null,
        MimoAnimationMode.Lively => TimeSpan.FromSeconds(0.25),
        MimoAnimationMode.Automatic when mood is PetMood.Focused or PetMood.Refreshed =>
            TimeSpan.FromSeconds(0.45),
        MimoAnimationMode.Automatic when mood is PetMood.Sleepy or PetMood.Tired =>
            TimeSpan.FromSeconds(1.8),
        MimoAnimationMode.Automatic => TimeSpan.FromSeconds(1.4),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    public static TimeSpan TransitionDuration(this MimoAnimationMode mode, PetMood mood) => mode switch
    {
        MimoAnimationMode.Still => TimeSpan.Zero,
        MimoAnimationMode.Lively => TimeSpan.FromSeconds(0.16),
        MimoAnimationMode.Automatic when mood is PetMood.Focused or PetMood.Refreshed =>
            TimeSpan.FromSeconds(0.16),
        MimoAnimationMode.Automatic when mood is PetMood.Sleepy or PetMood.Tired =>
            TimeSpan.FromSeconds(0.25),
        MimoAnimationMode.Automatic => TimeSpan.FromSeconds(0.22),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };
}
