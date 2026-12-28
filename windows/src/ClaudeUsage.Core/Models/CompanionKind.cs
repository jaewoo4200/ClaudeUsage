using System.Text.Json.Serialization;

namespace ClaudeUsage.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<CompanionKind>))]
public enum CompanionKind
{
    [JsonStringEnumMemberName("mimo")]
    Mimo,

    [JsonStringEnumMemberName("lumi")]
    Lumi,

    [JsonStringEnumMemberName("kumo")]
    Kumo,

    [JsonStringEnumMemberName("dot")]
    Dot,

    [JsonStringEnumMemberName("navi")]
    Navi,

    [JsonStringEnumMemberName("bori")]
    Bori,

    [JsonStringEnumMemberName("muru")]
    Muru,

    [JsonStringEnumMemberName("tori")]
    Tori,

    [JsonStringEnumMemberName("pico")]
    Pico,

    /// <summary>The pet the user picked inside the Codex app, drawn from its sprite sheet.</summary>
    [JsonStringEnumMemberName("codex")]
    Codex,
}

public static class CompanionKindExtensions
{
    public static string Id(this CompanionKind kind) => kind.ToString().ToLowerInvariant();

    public static string DisplayName(this CompanionKind kind) => kind switch
    {
        CompanionKind.Mimo => "Mimo",
        CompanionKind.Lumi => "Lumi",
        CompanionKind.Kumo => "Kumo",
        CompanionKind.Dot => "Dot",
        CompanionKind.Navi => "Navi",
        CompanionKind.Bori => "Bori",
        CompanionKind.Muru => "Muru",
        CompanionKind.Tori => "Tori",
        CompanionKind.Pico => "Pico",
        CompanionKind.Codex => "Codex Pet",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
