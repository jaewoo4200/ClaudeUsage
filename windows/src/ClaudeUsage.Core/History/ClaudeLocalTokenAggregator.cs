using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.Cost;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.History;

public sealed record ClaudeLocalTokenUsage(
    long TodayTokens,
    DateTimeOffset UpdatedAt,
    TokenCostEstimate? EstimatedCost = null)
{
    /// <summary>The count belongs to one local day and is unknown on any other.</summary>
    public long? TokensOn(DateTimeOffset now, TimeZoneInfo? timeZone = null) =>
        TodayTokens >= 0 && LocalDay.Of(UpdatedAt, timeZone) == LocalDay.Of(now, timeZone)
            ? TodayTokens
            : null;
}

/// <summary>The largest reading of one message, with the cost of that reading.</summary>
public readonly record struct ClaudeLogMessage(long Tokens, double? Cost);

/// <param name="Messages">Today's messages by identity. Nothing else from the log is kept.</param>
/// <param name="IsComplete">False when part of the file could not be read.</param>
public sealed record ClaudeLogFile(IReadOnlyDictionary<string, ClaudeLogMessage> Messages, bool IsComplete);

/// <summary>
/// Adds up today's Claude Code tokens and their API cost from its JSONL logs. A message that is
/// still streaming is logged several times with growing counts, so only its largest reading counts.
/// </summary>
public static class ClaudeLocalTokenAggregator
{
    private const int FileOverheadBytes = 128;
    private const int MessageOverheadBytes = 128;

    private static readonly string[] TokenFields =
    [
        "input_tokens",
        "output_tokens",
        "cache_creation_input_tokens",
        "cache_read_input_tokens",
    ];

    /// <param name="rootDirectory">The Claude Code projects folder.</param>
    /// <param name="now">The time of the scan. Later records do not count yet.</param>
    /// <param name="calendarTimeZone">Decides when today started.</param>
    /// <param name="cancellationToken">Stops the scan without a partial result.</param>
    /// <param name="cache">Pass the same cache every time to skip files that did not change.</param>
    /// <returns>Null when the folder does not exist.</returns>
    public static Task<ClaudeLocalTokenUsage?> ScanAsync(
        string rootDirectory,
        DateTimeOffset? now = null,
        TimeZoneInfo? calendarTimeZone = null,
        CancellationToken cancellationToken = default,
        LocalUsageFileCache<ClaudeLogFile>? cache = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        var window = LocalUsageScanWindow.ForToday(
            now ?? DateTimeOffset.Now,
            calendarTimeZone ?? TimeZoneInfo.Local);
        return Task.Run(
            () => Scan(rootDirectory, window, cache ?? new(), cancellationToken),
            cancellationToken);
    }

    private static ClaudeLocalTokenUsage? Scan(
        string rootDirectory,
        LocalUsageScanWindow window,
        LocalUsageFileCache<ClaudeLogFile> cache,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(rootDirectory))
        {
            return null;
        }

        var listing = LocalUsageLogFiles.ModifiedSince(rootDirectory, window.Start, cancellationToken);
        var isComplete = listing.IsComplete;
        var messages = new Dictionary<string, ClaudeLogMessage>(StringComparer.Ordinal);
        foreach (var path in listing.Paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = cache.Read(
                path,
                window.Start,
                window.Now,
                () => Parse(path, window, cancellationToken));
            isComplete &= file.IsComplete;
            foreach (var (identity, message) in file.Messages)
            {
                KeepLargest(messages, identity, message);
            }
        }

        return Summarize(messages.Values, window.Now, isComplete);
    }

    private static ClaudeLocalTokenUsage Summarize(
        IEnumerable<ClaudeLogMessage> messages,
        DateTimeOffset now,
        bool isComplete)
    {
        var tokens = 0L;
        var estimate = new TokenCostEstimate(now, IncompleteScan: !isComplete);
        foreach (var message in messages)
        {
            tokens = SaturatingAdd(tokens, message.Tokens);
            estimate = estimate.Include(message.Cost);
        }

        return new ClaudeLocalTokenUsage(tokens, now, estimate);
    }

    private static LocalUsageParsedFile<ClaudeLogFile> Parse(
        string path,
        LocalUsageScanWindow window,
        CancellationToken cancellationToken)
    {
        var messages = new Dictionary<string, ClaudeLogMessage>(StringComparer.Ordinal);
        DateTimeOffset? validUntil = null;
        var isComplete = LocalUsageLogReader.ForEachRecord(
            path,
            isRelevant: null,
            record =>
            {
                if (ReadMessage(record) is not { } entry || entry.At < window.Start)
                {
                    return;
                }

                if (entry.At > window.Now)
                {
                    validUntil = validUntil is { } earlier && earlier <= entry.At ? earlier : entry.At;
                    return;
                }

                KeepLargest(messages, entry.Identity, entry.Message);
            },
            cancellationToken);

        return new LocalUsageParsedFile<ClaudeLogFile>(
            new ClaudeLogFile(messages, isComplete),
            FileOverheadBytes
                + messages.Keys.Sum(identity => (long)MessageOverheadBytes + Encoding.UTF8.GetByteCount(identity)),
            isComplete,
            validUntil);
    }

    private static (string Identity, DateTimeOffset At, ClaudeLogMessage Message)? ReadMessage(JsonElement record)
    {
        if (!record.TryGetProperty("message", out var message)
            || message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty("usage", out var usage)
            || usage.ValueKind != JsonValueKind.Object
            || LocalUsageLogReader.ReadString(record, "timestamp") is not { } timestamp
            || LocalUsageLogReader.ReadTimestamp(timestamp) is not { } at)
        {
            return null;
        }

        // Repeated readings of a message can carry new timestamps, so the time only identifies
        // records that have no message id.
        var requestId = LocalUsageLogReader.ReadString(record, "requestId");
        var messageId = LocalUsageLogReader.ReadString(message, "id");
        var identity = $"{requestId}|{(string.IsNullOrEmpty(messageId) ? timestamp : messageId)}";
        var cost = TokenCostPricing.Cost(
            LocalUsageLogReader.ReadString(message, "model"),
            PricedTokenCounts.FromClaude(usage),
            at);
        return (identity, at, new ClaudeLogMessage(CountTokens(usage), cost));
    }

    /// <summary>Unreadable fields are left out, so one of them does not hide the others.</summary>
    private static long CountTokens(JsonElement usage) => TokenFields
        .Select(field => usage.TryGetProperty(field, out var value) ? LocalUsageLogReader.ReadCount(value) ?? 0 : 0)
        .Aggregate(0L, SaturatingAdd);

    /// <summary>A later reading with the same count replaces the earlier one, price included.</summary>
    private static void KeepLargest(
        Dictionary<string, ClaudeLogMessage> messages,
        string identity,
        ClaudeLogMessage message)
    {
        if (!messages.TryGetValue(identity, out var stored) || message.Tokens >= stored.Tokens)
        {
            messages[identity] = message;
        }
    }

    private static long SaturatingAdd(long left, long right) =>
        left > long.MaxValue - right ? long.MaxValue : left + right;
}
