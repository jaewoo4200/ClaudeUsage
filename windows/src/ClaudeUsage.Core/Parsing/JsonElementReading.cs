using System.Text.Json;

namespace ClaudeUsage.Core.Parsing;

/// <summary>
/// Strict reads from a JSON object: exact property names, and a value of another type is the same
/// as a missing one. Call them on objects only.
/// </summary>
internal static class JsonElementReading
{
    public static double? ReadNumber(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var number)
        && double.IsFinite(number)
            ? number
            : null;

    public static string? ReadString(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static DateTimeOffset? ReadTimestamp(this JsonElement element, string name) =>
        ClaudeTimestamp.Parse(element.ReadString(name));
}
