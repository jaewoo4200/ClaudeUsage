using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudeUsage.Core.Updates;

public sealed record PublishedReleaseAsset(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("size")] long Size);

/// <summary>The fields of a GitHub release the app looks at. None of them is trusted yet.</summary>
public sealed record PublishedRelease(
    [property: JsonPropertyName("tag_name")] string? TagName,
    [property: JsonPropertyName("html_url")] string? HtmlUrl,
    [property: JsonPropertyName("draft")] bool Draft,
    [property: JsonPropertyName("prerelease")] bool Prerelease,
    [property: JsonPropertyName("assets")] IReadOnlyList<PublishedReleaseAsset?>? Assets)
{
    /// <summary>Reads the answer of GitHub's release list.</summary>
    /// <exception cref="JsonException">The answer is not a list of releases.</exception>
    public static IReadOnlyList<PublishedRelease> ParseList(ReadOnlySpan<byte> json)
    {
        var releases = JsonSerializer.Deserialize<PublishedRelease?[]>(json)
            ?? throw new JsonException("The release list is empty.");
        return Array.AsReadOnly(releases.OfType<PublishedRelease>().ToArray());
    }
}
