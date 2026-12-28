using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>One usage row as every surface shows it: dropdown, widget, alerts and settings.</summary>
public sealed record UsageDisplayMetric(
    string Id,
    string Title,
    double Utilization,
    DateTimeOffset? ResetsAt,
    bool IsWeekly);

/// <summary>Turns provider readings into rows with the macOS order, titles and filters.</summary>
public static class UsageDisplayMetrics
{
    public const string FiveHourId = "five_hour";
    public const string SevenDayId = "seven_day";
    public const string ClaudeDesignId = "seven_day_omelette";
    public const string ClaudeFableId = "seven_day_fable";

    private static readonly string[] SparkMarkers = ["codex-spark", "codex_spark", "codex spark"];

    public static IReadOnlyList<UsageDisplayMetric> ForClaude(ClaudeUsageData? usage, AppLanguage language)
    {
        if (usage is null)
        {
            return [];
        }

        var rows = new List<UsageDisplayMetric>();
        Add(rows, FiveHourId, L10n.T("five_hour", language), usage.FiveHour, isWeekly: false);
        Add(rows, SevenDayId, L10n.T("seven_day", language), usage.SevenDay, isWeekly: true);
        Add(rows, ClaudeDesignId, L10n.T("claude_design", language), usage.SevenDayOmelette, isWeekly: true);
        Add(
            rows,
            ClaudeFableId,
            L10n.T("claude_fable", language),
            usage.SevenDayFable is { } fable
                ? fable with { ResetsAt = fable.ResetsAt ?? usage.SevenDay?.ResetsAt }
                : null,
            isWeekly: true);
        foreach (var (id, window) in usage.AdditionalSevenDayWindows.OrderBy(
                     entry => entry.Key,
                     StringComparer.Ordinal))
        {
            Add(rows, id, DynamicClaudeTitle(id, language), window, isWeekly: true);
        }

        return rows.AsReadOnly();
    }

    public static IReadOnlyList<UsageDisplayMetric> ForCodex(
        OpenAIUsageData? usage,
        AppLanguage language,
        bool includingSpark,
        DateTimeOffset now) =>
        usage is null
            ? []
            : Array.AsReadOnly(usage.Counters
                .Where(counter => includingSpark || !IsSpark(counter))
                .Select(counter => new UsageDisplayMetric(
                    counter.Id,
                    CodexTitle(counter, language),
                    counter.Window.UsedPercent,
                    counter.Window.GetResetTime(now),
                    counter.Kind.IsWeekly()))
                .ToArray());

    public static IReadOnlyList<UsageDisplayMetric> ForGemini(GeminiUsageData? usage, AppLanguage language)
    {
        var rows = new List<UsageDisplayMetric>();
        Add(rows, FiveHourId, usage?.FiveHour, isWeekly: false);
        Add(rows, SevenDayId, usage?.Weekly, isWeekly: true);
        return rows.AsReadOnly();

        void Add(List<UsageDisplayMetric> target, string id, GeminiUsageWindow? window, bool isWeekly)
        {
            if (window is not null)
            {
                target.Add(new(id, L10n.T(id, language), window.Utilization, window.ResetsAt, isWeekly));
            }
        }
    }

    public static bool IsSpark(OpenAIUsageCounter counter)
    {
        ArgumentNullException.ThrowIfNull(counter);
        var identity = $"{counter.Id} {counter.Name}";
        return SparkMarkers.Any(marker => identity.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Names a weekly limit the app does not know yet, such as <c>seven_day_new_model</c>.</summary>
    public static string DynamicClaudeTitle(string id, AppLanguage language)
    {
        var normalized = id.ToLowerInvariant();
        if (normalized.Contains("fable", StringComparison.Ordinal))
        {
            return L10n.T("claude_fable", language);
        }

        if (normalized.Contains("omelette", StringComparison.Ordinal))
        {
            return L10n.T("claude_design", language);
        }

        var words = normalized
            .Replace("seven_day_", string.Empty, StringComparison.Ordinal)
            .Replace("_usage", string.Empty, StringComparison.Ordinal)
            .Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..])
            .ToArray();
        return words.Length == 0 ? L10n.T("seven_day", language) : string.Join(' ', words);
    }

    private static string CodexTitle(OpenAIUsageCounter counter, AppLanguage language)
    {
        var window = L10n.T(counter.Kind.IsWeekly() ? "seven_day" : "five_hour", language);
        return string.IsNullOrEmpty(counter.Name) ? window : $"{counter.Name} · {window}";
    }

    private static void Add(
        List<UsageDisplayMetric> rows,
        string id,
        string title,
        ClaudeUsageWindow? window,
        bool isWeekly)
    {
        if (window is not null)
        {
            rows.Add(new(id, title, window.Utilization, window.ResetsAt, isWeekly));
        }
    }
}
