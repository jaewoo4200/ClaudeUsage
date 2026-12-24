namespace ClaudeUsage.Core.Models;

public enum TodayTokenStatus
{
    Available,
    Pending,
    Disabled,
    Unavailable,

    /// <summary>The user hid this provider: it is neither shown nor part of the total.</summary>
    Hidden,
}

public readonly record struct TodayTokenState
{
    private readonly long _tokens;

    private TodayTokenState(TodayTokenStatus status, long tokens = 0)
    {
        Status = status;
        _tokens = tokens;
    }

    public TodayTokenStatus Status { get; }

    public long? Count => Status == TodayTokenStatus.Available && _tokens >= 0 ? _tokens : null;

    public static TodayTokenState Pending { get; } = new(TodayTokenStatus.Pending);

    public static TodayTokenState Disabled { get; } = new(TodayTokenStatus.Disabled);

    public static TodayTokenState Unavailable { get; } = new(TodayTokenStatus.Unavailable);

    public static TodayTokenState Hidden { get; } = new(TodayTokenStatus.Hidden);

    public static TodayTokenState Available(long tokens) => new(TodayTokenStatus.Available, tokens);
}

/// <summary>Today's tokens per provider. Gemini reports no token counts, so it has no entry.</summary>
public sealed record TodayTokenSummary(
    TodayTokenState Claude,
    TodayTokenState Codex,
    OpenAITokenDailyBucket? LatestCodexBucket)
{
    /// <summary>The sum over the shown providers, only when every one of them has a count.</summary>
    public long? Total
    {
        get
        {
            var shown = Shown;
            return shown.Length > 0 && shown.All(state => state.Count is not null)
                ? SaturatingSum(shown)
                : null;
        }
    }

    /// <summary>The sum of the counts that did arrive, or null when none did.</summary>
    public long? ReportedTotal
    {
        get
        {
            var reported = Shown.Where(state => state.Count is not null).ToArray();
            return reported.Length > 0 ? SaturatingSum(reported) : null;
        }
    }

    public bool IsAnyPending =>
        Claude.Status == TodayTokenStatus.Pending || Codex.Status == TodayTokenStatus.Pending;

    private TodayTokenState[] Shown =>
        [.. new[] { Claude, Codex }.Where(state => state.Status != TodayTokenStatus.Hidden)];

    private static long SaturatingSum(IEnumerable<TodayTokenState> states) =>
        states.Aggregate(0L, (sum, state) =>
        {
            var count = state.Count ?? 0;
            return sum > long.MaxValue - count ? long.MaxValue : sum + count;
        });
}
