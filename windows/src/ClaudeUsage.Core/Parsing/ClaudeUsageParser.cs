using System.Text.Json;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Parsing;

/// <summary>
/// Reads the claude.ai usage response, ported from the macOS <c>UsageData</c>. Every field is
/// optional: <c>{}</c> is an account without limits, not an error.
/// </summary>
public static class ClaudeUsageParser
{
    internal const string FableKey = "seven_day_fable";
    internal const string BreakdownKey = "seven_day_breakdown";
    private const string FiveHourKey = "five_hour";
    private const string SevenDayKey = "seven_day";
    private const string SonnetKey = "seven_day_sonnet";
    private const string OpusKey = "seven_day_opus";
    private const string OmeletteKey = "seven_day_omelette";
    private const string ExtraUsageKey = "extra_usage";

    private static readonly HashSet<string> KnownKeys = new(StringComparer.Ordinal)
    {
        FiveHourKey,
        SevenDayKey,
        SonnetKey,
        OpusKey,
        OmeletteKey,
        FableKey,
        BreakdownKey,
        ExtraUsageKey,
    };

    /// <exception cref="JsonException">The response is not a readable JSON object.</exception>
    public static ClaudeUsageData Parse(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        try
        {
            return ParseRoot(document.RootElement);
        }
        catch (InvalidOperationException exception)
        {
            // Thrown for a text that holds half of a Unicode surrogate pair.
            throw new JsonException("The Claude usage response contains an unreadable text.", exception);
        }
    }

    private static ClaudeUsageData ParseRoot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The Claude usage response must be a JSON object.");
        }

        var sevenDay = ReadWindow(root, SevenDayKey);
        return new ClaudeUsageData(
            ReadWindow(root, FiveHourKey),
            sevenDay,
            ReadWindow(root, SonnetKey),
            ReadWindow(root, OpusKey),
            ReadWindow(root, OmeletteKey),
            ClaudeFableSelector.Select(root, ReadWindow(root, FableKey), sevenDay?.ResetsAt),
            ReadExtraUsage(root),
            ReadDynamicWindows(root),
            root.TryGetProperty(BreakdownKey, out var breakdown)
                ? ClaudeBreakdownParser.Parse(breakdown)
                : null);
    }

    /// <summary>Limits the app does not know yet, such as <c>seven_day_new_model</c>.</summary>
    private static Dictionary<string, ClaudeUsageWindow> ReadDynamicWindows(JsonElement root)
    {
        var windows = new Dictionary<string, ClaudeUsageWindow>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        {
            if (IsDynamicKey(property.Name) && ReadWindow(property.Value) is { } window)
            {
                windows[property.Name] = window;
            }
        }

        return windows;
    }

    private static bool IsDynamicKey(string key) =>
        !KnownKeys.Contains(key)
        && (key.StartsWith("seven_day_", StringComparison.OrdinalIgnoreCase)
            || key.Contains("fable", StringComparison.OrdinalIgnoreCase));

    private static ClaudeUsageWindow? ReadWindow(JsonElement root, string key) =>
        root.TryGetProperty(key, out var element) ? ReadWindow(element) : null;

    /// <summary>
    /// <c>utilization</c> is already a percentage here, so 1 means 1%. Only a JSON number counts,
    /// and zero is a real reading. A bad reset time does not discard the reading.
    /// </summary>
    private static ClaudeUsageWindow? ReadWindow(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && element.ReadNumber("utilization") is { } utilization and >= 0
            ? new ClaudeUsageWindow(utilization, element.ReadTimestamp("resets_at"))
            : null;

    private static ClaudeExtraUsage? ReadExtraUsage(JsonElement root) =>
        root.TryGetProperty(ExtraUsageKey, out var extra) && extra.ValueKind == JsonValueKind.Object
            ? new ClaudeExtraUsage(
                extra.TryGetProperty("is_enabled", out var enabled) && enabled.ValueKind == JsonValueKind.True,
                extra.ReadNumber("monthly_limit") ?? 0,
                extra.ReadNumber("used_credits") ?? 0,
                extra.ReadNumber("utilization") ?? 0,
                extra.ReadString("currency"))
            : null;
}
