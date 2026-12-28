using System.Text.Json;

namespace ClaudeUsage.Core.Gemini;

/// <summary>
/// One entry of the <c>errors</c> list beside the data. The list is only a hint, so an entry with
/// an unknown shape is kept without a code instead of failing the whole answer.
/// </summary>
/// <param name="Code">The status number, or null when there is no usable one.</param>
/// <param name="Path">The part of the query it is about, or null when it is about all of it.</param>
internal sealed record GeminiResponseError(long? Code, IReadOnlyList<string>? Path)
{
    private const long PermissionDenied = 7;
    private const long Unauthenticated = 16;
    private const string ViewerSegment = "viewer";
    private const string RpcsSegment = "rpcs";

    private static readonly string[] UsagePath = [ViewerSegment, RpcsSegment, "getUsageInfo"];

    // An unreadable path must not pass for an error about the whole query.
    private static readonly string[] InvalidPath = [string.Empty];

    public static IReadOnlyList<GeminiResponseError> ReadAll(JsonElement envelope) =>
        envelope.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array
            ? [.. errors.EnumerateArray().Select(Read)]
            : [];

    /// <summary>
    /// An expired session is reported either on the usage query itself, or as a refused usage
    /// query next to another account query that says "not signed in". A refusal alone proves
    /// nothing.
    /// </summary>
    public static bool ShowExpiredSession(IReadOnlyList<GeminiResponseError> errors) =>
        errors.Any(error => error.Code == Unauthenticated && error.CoversUsage)
        || (errors.Any(error => error.Code == PermissionDenied
                && error.Path is { Count: > 0 }
                && error.CoversUsage)
            && errors.Any(error => error.Code == Unauthenticated && error.IsAccountQuery));

    private bool CoversUsage =>
        Path is not { Count: > 0 } path
        || path.Zip(UsagePath).All(pair => pair.First == pair.Second);

    private bool IsAccountQuery =>
        Path is { Count: >= 3 } path
        && path[0] == ViewerSegment
        && path.All(segment => segment.Length > 0)
        && (path[1] == RpcsSegment || (path.Count >= 4 && path[2] == RpcsSegment));

    private static GeminiResponseError Read(JsonElement error) =>
        error.ValueKind == JsonValueKind.Object
            ? new GeminiResponseError(ReadCode(error), ReadPath(error))
            : new GeminiResponseError(Code: null, Path: null);

    private static long? ReadCode(JsonElement error) =>
        error.TryGetProperty("extensions", out var extensions)
        && extensions.ValueKind == JsonValueKind.Object
        && extensions.TryGetProperty("status", out var status)
        && status.ValueKind == JsonValueKind.Object
        && status.TryGetProperty("code", out var code)
        && code.ValueKind == JsonValueKind.Number
        && code.TryGetInt64(out var number)
            ? number
            : null;

    private static string[]? ReadPath(JsonElement error)
    {
        if (!error.TryGetProperty("path", out var path) || path.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (path.ValueKind != JsonValueKind.Array
            || path.EnumerateArray().Any(segment => segment.ValueKind != JsonValueKind.String))
        {
            return InvalidPath;
        }

        try
        {
            return [.. path.EnumerateArray().Select(segment => segment.GetString() ?? string.Empty)];
        }
        catch (InvalidOperationException)
        {
            // The text has a broken escape.
            return InvalidPath;
        }
    }
}
