using System.Text.Json.Serialization;
using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Models;

public sealed record UsageHistoryCounter(string Id, string Label, double Utilization);

[JsonConverter(typeof(JsonStringEnumConverter<UsageProvider>))]
public enum UsageProvider
{
    [JsonStringEnumMemberName("claude")]
    Claude,

    [JsonStringEnumMemberName("codex")]
    Codex,

    [JsonStringEnumMemberName("gemini")]
    Gemini,
}

public sealed record UsagePressureSource(
    string Id,
    string Label,
    UsageProvider Provider,
    double Utilization);

public sealed class UsageHistorySnapshot
{
    public UsageHistorySnapshot(
        double? claudeFiveHour = null,
        double? claudeWeekly = null,
        double? claudeModelMaximum = null,
        double? openAIFiveHour = null,
        double? openAIWeekly = null,
        double? openAIModelMaximum = null,
        long? claudeTodayTokens = null,
        long? openAITodayTokens = null,
        IEnumerable<UsageHistoryCounter>? claudeModelCounters = null,
        IEnumerable<UsageHistoryCounter>? openAIModelCounters = null,
        double? geminiFiveHour = null,
        double? geminiWeekly = null)
    {
        ClaudeFiveHour = Finite(claudeFiveHour);
        ClaudeWeekly = Finite(claudeWeekly);
        ClaudeModelMaximum = Finite(claudeModelMaximum);
        OpenAIFiveHour = Finite(openAIFiveHour);
        OpenAIWeekly = Finite(openAIWeekly);
        OpenAIModelMaximum = Finite(openAIModelMaximum);
        ClaudeTodayTokens = claudeTodayTokens;
        OpenAITodayTokens = openAITodayTokens;
        // A locally edited or partially recovered JSON file can contain null
        // array elements even though the public model is non-nullable.
        // The weekly breakdown is a service mix, not a limit, so it never counts as one.
        ClaudeModelCounters = FiniteCounters(claudeModelCounters)
            .Where(counter => counter.Id != BreakdownCounterId)
            .ToArray()
            .AsReadOnly();
        OpenAIModelCounters = FiniteCounters(openAIModelCounters).ToArray().AsReadOnly();
        GeminiFiveHour = Finite(geminiFiveHour);
        GeminiWeekly = Finite(geminiWeekly);
    }

    private const string BreakdownCounterId = "seven_day_breakdown";

    public double? ClaudeFiveHour { get; }

    public double? ClaudeWeekly { get; }

    /// <summary>
    /// Legacy aggregate retained for samples written before individual model counters.
    /// It is ignored whenever <see cref="ClaudeModelCounters"/> contains values.
    /// </summary>
    public double? ClaudeModelMaximum { get; }

    public double? OpenAIFiveHour { get; }

    public double? OpenAIWeekly { get; }

    /// <summary>
    /// Legacy aggregate retained for samples written before individual model counters.
    /// It is ignored whenever <see cref="OpenAIModelCounters"/> contains values.
    /// </summary>
    public double? OpenAIModelMaximum { get; }

    public long? ClaudeTodayTokens { get; }

    public long? OpenAITodayTokens { get; }

    public IReadOnlyList<UsageHistoryCounter> ClaudeModelCounters { get; }

    public IReadOnlyList<UsageHistoryCounter> OpenAIModelCounters { get; }

    public double? GeminiFiveHour { get; }

    public double? GeminiWeekly { get; }

    [JsonIgnore]
    public IReadOnlyList<UsagePressureSource> PressureSources
    {
        get
        {
            var sources = new List<UsagePressureSource>();
            AppendSource(sources, ClaudeFiveHour, "claude-five-hour", "Claude 5-hour", UsageProvider.Claude);
            AppendSource(sources, ClaudeWeekly, "claude-weekly", "Claude weekly", UsageProvider.Claude);
            AppendSource(sources, OpenAIFiveHour, "codex-five-hour", "Codex 5-hour", UsageProvider.Codex);
            AppendSource(sources, OpenAIWeekly, "codex-weekly", "Codex weekly", UsageProvider.Codex);
            AppendSource(sources, GeminiFiveHour, "gemini-five-hour", "Gemini 5-hour", UsageProvider.Gemini);
            AppendSource(sources, GeminiWeekly, "gemini-weekly", "Gemini weekly", UsageProvider.Gemini);

            sources.AddRange(ClaudeModelCounters
                .Where(HasId)
                .Select(counter => new UsagePressureSource(
                    counter.Id,
                    counter.Label,
                    UsageProvider.Claude,
                    counter.Utilization)));
            sources.AddRange(OpenAIModelCounters
                .Where(HasId)
                .Select(counter => new UsagePressureSource(
                    counter.Id,
                    counter.Label,
                    UsageProvider.Codex,
                    counter.Utilization)));

            if (ClaudeModelCounters.Count == 0)
            {
                AppendSource(
                    sources,
                    ClaudeModelMaximum,
                    "claude-model-maximum",
                    "Claude model limit",
                    UsageProvider.Claude);
            }

            if (OpenAIModelCounters.Count == 0)
            {
                AppendSource(
                    sources,
                    OpenAIModelMaximum,
                    "codex-model-maximum",
                    "Codex model limit",
                    UsageProvider.Codex);
            }

            return Array.AsReadOnly(sources
                .OrderByDescending(source => source.Utilization)
                .ThenBy(source => source.Id, StringComparer.Ordinal)
                .ToArray());
        }
    }

    [JsonIgnore]
    public UsagePressureSource? PressureSource => PressureSources.FirstOrDefault();

    [JsonIgnore]
    public double? Pressure => PressureSource?.Utilization;

    /// <summary>
    /// Null unless Claude and Codex both have a total for the day, so a late daily total is never
    /// mistaken for a day without usage. Gemini reports no tokens.
    /// </summary>
    [JsonIgnore]
    public long? TodayTokens =>
        ClaudeTodayTokens is { } claude && OpenAITodayTokens is { } codex
            ? SaturatingAdd(claude, codex)
            : null;

    [JsonIgnore]
    public bool HasUsage => Pressure is not null;

    public UsagePressureSource? PressureSourceFor(UsageProvider provider) =>
        PressureSources.FirstOrDefault(source => source.Provider == provider);

    public double? PressureFor(UsageProvider provider) => PressureSourceFor(provider)?.Utilization;

    public UsageHistorySnapshot WithClaudeTodayTokens(long? todayTokens) => new(
        ClaudeFiveHour,
        ClaudeWeekly,
        ClaudeModelMaximum,
        OpenAIFiveHour,
        OpenAIWeekly,
        OpenAIModelMaximum,
        todayTokens,
        OpenAITodayTokens,
        ClaudeModelCounters,
        OpenAIModelCounters,
        GeminiFiveHour,
        GeminiWeekly);

    /// <summary>The same reading without the providers the user hid.</summary>
    public UsageHistorySnapshot Visible(bool showClaude, bool showCodex, bool showGemini = true) => new(
        showClaude ? ClaudeFiveHour : null,
        showClaude ? ClaudeWeekly : null,
        showClaude ? ClaudeModelMaximum : null,
        showCodex ? OpenAIFiveHour : null,
        showCodex ? OpenAIWeekly : null,
        showCodex ? OpenAIModelMaximum : null,
        showClaude ? ClaudeTodayTokens : null,
        showCodex ? OpenAITodayTokens : null,
        showClaude ? ClaudeModelCounters : null,
        showCodex ? OpenAIModelCounters : null,
        showGemini ? GeminiFiveHour : null,
        showGemini ? GeminiWeekly : null);

    /// <summary>
    /// JSON has no infinity, but a number like 1e400 is read as one and could not be written again.
    /// </summary>
    private static double? Finite(double? value) =>
        value is { } number && double.IsFinite(number) ? number : null;

    private static IEnumerable<UsageHistoryCounter> FiniteCounters(IEnumerable<UsageHistoryCounter>? counters) =>
        (counters ?? [])
            .OfType<UsageHistoryCounter>()
            .Where(counter => double.IsFinite(counter.Utilization));

    private static bool HasId(UsageHistoryCounter counter) => !string.IsNullOrWhiteSpace(counter.Id);

    private static void AppendSource(
        ICollection<UsagePressureSource> sources,
        double? value,
        string id,
        string label,
        UsageProvider provider)
    {
        if (value is not { } utilization)
        {
            return;
        }

        sources.Add(new UsagePressureSource(id, label, provider, utilization));
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0 && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        if (right < 0 && left < long.MinValue - right)
        {
            return long.MinValue;
        }

        return left + right;
    }
}

public sealed class UsageHistorySample
{
    [JsonConstructor]
    public UsageHistorySample(
        DateTimeOffset timestamp,
        double? claudeFiveHour = null,
        double? claudeWeekly = null,
        double? claudeModelMaximum = null,
        double? openAIFiveHour = null,
        double? openAIWeekly = null,
        double? openAIModelMaximum = null,
        long? claudeTodayTokens = null,
        long? openAITodayTokens = null,
        UsageHistoryCounter[]? claudeModelCounters = null,
        UsageHistoryCounter[]? openAIModelCounters = null,
        double? geminiFiveHour = null,
        double? geminiWeekly = null)
    {
        Timestamp = timestamp;
        ClaudeFiveHour = claudeFiveHour;
        ClaudeWeekly = claudeWeekly;
        ClaudeModelMaximum = claudeModelMaximum;
        OpenAIFiveHour = openAIFiveHour;
        OpenAIWeekly = openAIWeekly;
        OpenAIModelMaximum = openAIModelMaximum;
        ClaudeTodayTokens = claudeTodayTokens;
        OpenAITodayTokens = openAITodayTokens;
        ClaudeModelCounters = claudeModelCounters;
        OpenAIModelCounters = openAIModelCounters;
        GeminiFiveHour = geminiFiveHour;
        GeminiWeekly = geminiWeekly;
    }

    public UsageHistorySample(DateTimeOffset timestamp, UsageHistorySnapshot snapshot)
        : this(
            timestamp,
            snapshot.ClaudeFiveHour,
            snapshot.ClaudeWeekly,
            snapshot.ClaudeModelMaximum,
            snapshot.OpenAIFiveHour,
            snapshot.OpenAIWeekly,
            snapshot.OpenAIModelMaximum,
            snapshot.ClaudeTodayTokens,
            snapshot.OpenAITodayTokens,
            snapshot.ClaudeModelCounters.Count == 0 ? null : snapshot.ClaudeModelCounters.ToArray(),
            snapshot.OpenAIModelCounters.Count == 0 ? null : snapshot.OpenAIModelCounters.ToArray(),
            snapshot.GeminiFiveHour,
            snapshot.GeminiWeekly)
    {
    }

    [JsonConverter(typeof(UsageHistoryTimestampConverter))]
    public DateTimeOffset Timestamp { get; }

    public double? ClaudeFiveHour { get; }

    public double? ClaudeWeekly { get; }

    public double? ClaudeModelMaximum { get; }

    public double? OpenAIFiveHour { get; }

    public double? OpenAIWeekly { get; }

    public double? OpenAIModelMaximum { get; }

    public long? ClaudeTodayTokens { get; }

    public long? OpenAITodayTokens { get; }

    public UsageHistoryCounter[]? ClaudeModelCounters { get; }

    public UsageHistoryCounter[]? OpenAIModelCounters { get; }

    public double? GeminiFiveHour { get; }

    public double? GeminiWeekly { get; }

    [JsonIgnore]
    public UsageHistorySnapshot Snapshot => new(
        ClaudeFiveHour,
        ClaudeWeekly,
        ClaudeModelMaximum,
        OpenAIFiveHour,
        OpenAIWeekly,
        OpenAIModelMaximum,
        ClaudeTodayTokens,
        OpenAITodayTokens,
        ClaudeModelCounters,
        OpenAIModelCounters,
        GeminiFiveHour,
        GeminiWeekly);
}

public sealed record UsageTrend(
    IReadOnlyList<double> Points,
    double? DeltaPercent,
    double? PercentPerHour,
    long? RecentTokenDelta,
    bool ResetDetected)
{
    public static UsageTrend Empty { get; } = new([], null, null, null, false);
}
