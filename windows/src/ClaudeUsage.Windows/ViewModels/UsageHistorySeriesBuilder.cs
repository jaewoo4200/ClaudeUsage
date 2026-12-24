using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// Turns stored samples into chart lines. Colours go to the lines in the order in which they first
/// appear, so an account without Gemini starts with blue for Claude, as on macOS.
/// </summary>
internal static class UsageHistorySeriesBuilder
{
    // Swift Charts uses the system colours blue, green, orange, purple, red, cyan and yellow.
    private static readonly Brush[] LightPalette = Brushes(
        "#0088FF", "#34C759", "#FF8D28", "#CB30E0", "#FF383C", "#00C0E8", "#FFCC00", "#6B68FF");

    private static readonly Brush[] DarkPalette = Brushes(
        "#0091FF", "#30D158", "#FF9230", "#DB34F2", "#FF4245", "#3CD3FE", "#FFD600", "#6B68FF");

    /// <param name="samples">Oldest first.</param>
    /// <param name="scope">The services to draw.</param>
    /// <param name="language">Language of the fixed line names. Model names are stored text.</param>
    /// <param name="isDark">Selects the colours for a dark window.</param>
    public static IReadOnlyList<UsageHistoryChartSeries> Build(
        IReadOnlyList<UsageHistorySample> samples,
        UsageHistoryProviderScope scope,
        AppLanguage language,
        bool isDark)
    {
        var lines = new Dictionary<string, Line>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var sample in samples)
        {
            foreach (var reading in Readings(sample, language))
            {
                if (!scope.Includes(reading.Provider)
                    || reading.Value is not { } value
                    || !double.IsFinite(value))
                {
                    continue;
                }

                if (!lines.TryGetValue(reading.Id, out var line))
                {
                    line = new Line(reading.Provider);
                    lines.Add(reading.Id, line);
                    order.Add(reading.Id);
                }

                // A model can be renamed while its samples are kept. The newest name wins.
                line.Label = reading.Label;
                line.Points.Add(new UsageHistoryChartPoint(sample.Timestamp, Math.Clamp(value, 0, 100)));
            }
        }

        var palette = isDark ? DarkPalette : LightPalette;
        return [.. order.Select((id, index) => new UsageHistoryChartSeries(
            id,
            lines[id].Label,
            lines[id].Provider,
            palette[index % palette.Length],
            lines[id].Points.AsReadOnly()))];
    }

    private static IEnumerable<Reading> Readings(UsageHistorySample sample, AppLanguage language)
    {
        const UsageProvider Claude = UsageProvider.Claude;
        const UsageProvider Codex = UsageProvider.Codex;
        const UsageProvider Gemini = UsageProvider.Gemini;

        yield return new("gemini-five-hour", $"Gemini · {L10n.T("five_hour", language)}", Gemini, sample.GeminiFiveHour);
        yield return new("gemini-weekly", $"Gemini · {L10n.T("seven_day", language)}", Gemini, sample.GeminiWeekly);
        yield return new("claude-five-hour", L10n.T("history_series_claude_five", language), Claude, sample.ClaudeFiveHour);
        yield return new("claude-weekly", L10n.T("history_series_claude_weekly", language), Claude, sample.ClaudeWeekly);
        yield return new("codex-five-hour", L10n.T("history_series_codex_five", language), Codex, sample.OpenAIFiveHour);
        yield return new("codex-weekly", L10n.T("history_series_codex_weekly", language), Codex, sample.OpenAIWeekly);

        foreach (var reading in ModelReadings("claude", "Claude · Model", Claude, sample.ClaudeModelCounters, sample.ClaudeModelMaximum))
        {
            yield return reading;
        }

        foreach (var reading in ModelReadings("codex", "Codex · Model", Codex, sample.OpenAIModelCounters, sample.OpenAIModelMaximum))
        {
            yield return reading;
        }
    }

    /// <summary>The maximum stands in only for samples from before models were stored one by one.</summary>
    private static IEnumerable<Reading> ModelReadings(
        string prefix,
        string maximumLabel,
        UsageProvider provider,
        UsageHistoryCounter[]? counters,
        double? maximum) =>
        counters is { Length: > 0 }
            ? counters
                .Where(counter => counter is not null && !string.IsNullOrWhiteSpace(counter.Id))
                .Select(counter => new Reading($"{prefix}-{counter.Id}", counter.Label, provider, counter.Utilization))
            : [new Reading($"{prefix}-model-maximum", maximumLabel, provider, maximum)];

    private static Brush[] Brushes(params string[] colors) =>
        [.. colors.Select(color =>
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            return brush;
        })];

    private readonly record struct Reading(string Id, string Label, UsageProvider Provider, double? Value);

    private sealed class Line(UsageProvider provider)
    {
        public UsageProvider Provider { get; } = provider;

        public string Label { get; set; } = string.Empty;

        public List<UsageHistoryChartPoint> Points { get; } = [];
    }
}
