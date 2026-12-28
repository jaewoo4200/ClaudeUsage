using System.Globalization;
using System.Text.Json;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Parsing;

/// <summary>
/// Finds the weekly Claude Fable limit. claude.ai sends it as <c>seven_day_fable</c>, somewhere
/// inside a list of limits, or both, so the whole response is searched and the most plausible
/// reading wins. Scores and key lists are those of the macOS <c>UsageData</c>.
/// </summary>
internal sealed class ClaudeFableSelector
{
    private const string Fable = "fable";
    private const string UtilizationKey = "utilization";
    private const int MaximumIdentityDepth = 5;

    private const int DirectWindowConfidence = 110;
    private const int UtilizationConfidence = 100;
    private const int OtherPercentConfidence = 90;
    private const int RatioConfidence = 80;

    private const int FiveHourPenalty = -1000;
    private const int WeeklyPathBonus = 30;
    private const int SameResetBonus = 60;
    private const int OtherResetPenalty = -120;
    private const int ZeroReadingMargin = 80;
    private static readonly TimeSpan SameResetTolerance = TimeSpan.FromSeconds(60);

    private static readonly string[] PercentKeys =
    [
        UtilizationKey,
        "usage_percentage",
        "usage_percent",
        "used_percentage",
        "used_percent",
        "percentage",
        "percent",
        "percent_used",
    ];

    private static readonly string[] UsedKeys =
        ["used", "used_credits", "used_tokens", "current", "consumed", "value"];

    private static readonly string[] LimitKeys =
        ["limit", "monthly_limit", "token_limit", "max", "total", "quota"];

    private static readonly string[] ResetKeys =
        ["resets_at", "reset_at", "resetsAt", "resetAt", "reset_time", "resetTime"];

    private static readonly HashSet<string> IdentityKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "id",
        "key",
        "name",
        "title",
        "label",
        "model",
        "model_name",
        "modelName",
        "display_name",
        "displayName",
        "slug",
        "type",
    };

    private static readonly HashSet<string> NestedWindowKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "usage",
        "usage_window",
        "usageWindow",
        "window",
        "limit",
        "limits",
        "quota",
        "rate_limit",
        "rateLimit",
        "weekly",
        "week",
        "seven_day",
        "sevenDay",
    };

    private static readonly HashSet<string> BroadContainerKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "five_hour",
        "fiveHour",
        "seven_day",
        "sevenDay",
    };

    private readonly bool _hasDirectWindow;
    private readonly DateTimeOffset? _weeklyReset;

    private ClaudeFableSelector(bool hasDirectWindow, DateTimeOffset? weeklyReset)
    {
        _hasDirectWindow = hasDirectWindow;
        _weeklyReset = weeklyReset;
    }

    /// <param name="root">The whole usage response, a JSON object.</param>
    /// <param name="direct">The top-level <c>seven_day_fable</c> window, if it is valid.</param>
    /// <param name="weeklyReset">Fable resets together with the weekly limit when this is known.</param>
    public static ClaudeUsageWindow? Select(
        JsonElement root,
        ClaudeUsageWindow? direct,
        DateTimeOffset? weeklyReset) =>
        new ClaudeFableSelector(direct is not null, weeklyReset).Select(root, direct);

    private ClaudeUsageWindow? Select(JsonElement root, ClaudeUsageWindow? direct)
    {
        var found = Best(FindCandidates(root, path: string.Empty));
        var selected = Best(
        [
            direct is null
                ? null
                : new Candidate(direct, DirectWindowConfidence, ClaudeUsageParser.FableKey),
            found is null
                ? null
                : new Candidate(FollowWeeklyReset(found.Window), UtilizationConfidence, ClaudeUsageParser.FableKey),
        ]);
        return selected is null ? null : FollowWeeklyReset(selected.Window);
    }

    private ClaudeUsageWindow FollowWeeklyReset(ClaudeUsageWindow window) =>
        window with { ResetsAt = _weeklyReset ?? window.ResetsAt };

    /// <summary>Visits the response in document order.</summary>
    private IEnumerable<Candidate> FindCandidates(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (HasFableContext(value, path)
                && ReadCandidate(value, path, allowNested: !IsBroadContainer(value)) is { } candidate)
            {
                yield return candidate;
            }

            foreach (var property in LimitProperties(value))
            {
                foreach (var nested in FindCandidates(property.Value, Append(path, property.Name)))
                {
                    yield return nested;
                }
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var (index, item) in value.EnumerateArray().Index())
            {
                var itemPath = Append(path, index.ToString(CultureInfo.InvariantCulture));
                foreach (var nested in FindCandidates(item, itemPath))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>The best reading an object holds itself or in a nested usage window.</summary>
    private Candidate? ReadCandidate(JsonElement element, string path, bool allowNested)
    {
        if (IsFiveHourPath(path))
        {
            return null;
        }

        var own = ReadPercentages(element, path).Concat(ReadRatios(element, path));
        return Best(allowNested ? own.Append(ReadNested(element, path)) : own);
    }

    private IEnumerable<Candidate?> ReadPercentages(JsonElement element, string path)
    {
        // The strict reader already took this object's numbers as percentages. Scaling them here
        // would turn 1% into 100%.
        var isAlreadyPercent = _hasDirectWindow && path == ClaudeUsageParser.FableKey;
        var reset = ReadReset(element);
        return
            from key in PercentKeys
            let value = ReadLenientNumber(element, key)
            where value is not null
            select new Candidate(
                new ClaudeUsageWindow(isAlreadyPercent ? value.Value : ToPercent(value.Value), reset),
                key == UtilizationKey ? UtilizationConfidence : OtherPercentConfidence,
                Append(path, key));
    }

    private static IEnumerable<Candidate?> ReadRatios(JsonElement element, string path)
    {
        var reset = ReadReset(element);
        return
            from usedKey in UsedKeys
            let used = ReadLenientNumber(element, usedKey)
            where used is not null
            from limitKey in LimitKeys
            let limit = ReadLenientNumber(element, limitKey)
            where limit > 0
            select new Candidate(
                new ClaudeUsageWindow(ToPercent(used.Value / limit.Value), reset),
                RatioConfidence,
                Append(Append(path, usedKey), limitKey));
    }

    private Candidate? ReadNested(JsonElement element, string path) => Best(
        from property in LimitProperties(element)
        where property.Value.ValueKind == JsonValueKind.Object
        let childPath = Append(path, property.Name)
        where NestedWindowKeys.Contains(property.Name) || HasFableContext(property.Value, childPath)
        let candidate = ReadCandidate(property.Value, childPath, allowNested: true)
        where candidate is not null
        select candidate with { Confidence = candidate.Confidence - 1 });

    /// <summary>
    /// Leaves out the weekly breakdown: a service in it that is called Fable has a share of the
    /// usage, not a limit.
    /// </summary>
    private static IEnumerable<JsonProperty> LimitProperties(JsonElement element) =>
        element.EnumerateObject().Where(property => !property.NameEquals(ClaudeUsageParser.BreakdownKey));

    private Candidate? Best(IEnumerable<Candidate?> candidates) => candidates.Aggregate(
        (Candidate?)null,
        (best, candidate) => candidate is not null && IsBetter(candidate, best) ? candidate : best);

    private bool IsBetter(Candidate candidate, Candidate? current)
    {
        if (current is null)
        {
            return true;
        }

        var score = Score(candidate);
        var currentScore = Score(current);
        var utilization = candidate.Window.Utilization;
        var currentUtilization = current.Window.Utilization;

        // A zero is often a placeholder, so it needs a clear lead over a real reading.
        if (utilization > 0 && currentUtilization == 0)
        {
            return score >= currentScore - ZeroReadingMargin;
        }

        if (utilization == 0 && currentUtilization > 0)
        {
            return score > currentScore + ZeroReadingMargin;
        }

        return score != currentScore ? score > currentScore : utilization > currentUtilization;
    }

    private int Score(Candidate candidate)
    {
        var score = candidate.Confidence;
        if (IsFiveHourPath(candidate.Path))
        {
            score += FiveHourPenalty;
        }

        if (candidate.Path.Contains("seven_day", StringComparison.Ordinal)
            || candidate.Path.Contains("week", StringComparison.Ordinal))
        {
            score += WeeklyPathBonus;
        }

        if (candidate.Window.ResetsAt is { } reset && _weeklyReset is { } weeklyReset)
        {
            score += (reset - weeklyReset).Duration() < SameResetTolerance
                ? SameResetBonus
                : OtherResetPenalty;
        }

        return score;
    }

    private static bool HasFableContext(JsonElement element, string path) =>
        path.Contains(Fable, StringComparison.Ordinal) || HasFableIdentity(element, depth: 0);

    private static bool HasFableIdentity(JsonElement value, int depth)
    {
        if (depth >= MaximumIdentityDepth)
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Object => value.EnumerateObject().Any(property =>
                NamesFable(property.Name)
                || (IdentityKeys.Contains(property.Name) && NamesFable(TextOf(property.Value)))
                || HasFableIdentity(property.Value, depth + 1)),
            JsonValueKind.Array => value.EnumerateArray().Any(item => HasFableIdentity(item, depth + 1)),
            _ => false,
        };
    }

    private static bool NamesFable(string text) => text.Contains(Fable, StringComparison.OrdinalIgnoreCase);

    private static string TextOf(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();

    /// <summary>An object that lists several windows belongs to more than one model or period.</summary>
    private static bool IsBroadContainer(JsonElement element) =>
        element.EnumerateObject().Any(property => BroadContainerKeys.Contains(property.Name));

    private static bool IsFiveHourPath(string path) =>
        path.Contains("five_hour", StringComparison.Ordinal)
        || path.Contains("fivehour", StringComparison.Ordinal)
        || path.Contains("5_hour", StringComparison.Ordinal);

    private static DateTimeOffset? ReadReset(JsonElement element) => ResetKeys
        .Select(key => element.ReadTimestamp(key))
        .FirstOrDefault(reset => reset is not null);

    /// <summary>A number, also when it is sent as text. Negative values are no readings.</summary>
    private static double? ReadLenientNumber(JsonElement element, string key)
    {
        const NumberStyles Styles = NumberStyles.AllowLeadingSign
            | NumberStyles.AllowDecimalPoint
            | NumberStyles.AllowExponent;
        var number = element.ReadNumber(key)
            ?? (double.TryParse(element.ReadString(key), Styles, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null);
        return number is { } value && double.IsFinite(value) && value >= 0 ? value : null;
    }

    /// <summary>Limits are sent as a fraction or as a percentage, and only the size tells which.</summary>
    private static double ToPercent(double value) => value <= 1 ? value * 100 : value;

    /// <summary>Keys and array indexes from the root, lower case, joined with points.</summary>
    private static string Append(string path, string key)
    {
        var name = key.ToLowerInvariant();
        return path.Length == 0 ? name : $"{path}.{name}";
    }

    private sealed record Candidate(ClaudeUsageWindow Window, int Confidence, string Path);
}
