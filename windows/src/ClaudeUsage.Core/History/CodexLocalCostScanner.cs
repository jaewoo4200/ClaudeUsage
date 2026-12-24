using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.Cost;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.History;

/// <summary>One request. Without an identity it cannot be told apart from a copy, so it has no cost.</summary>
public readonly record struct CodexLogRequest(string? Identity, double? Cost);

/// <param name="Requests">Today's requests. Nothing else from the log is kept.</param>
/// <param name="IsComplete">
/// False when part of the file could not be read, or when it only holds running totals written
/// by an older Codex, which cannot be split into requests.
/// </param>
public sealed record CodexLogFile(IReadOnlyList<CodexLogRequest> Requests, bool IsComplete);

/// <summary>
/// Estimates today's Codex API cost from the request records in its session logs. Running
/// thread totals are never priced, because they would count the same tokens again.
/// </summary>
public static class CodexLocalCostScanner
{
    private const int FileOverheadBytes = 128;
    private const int RequestOverheadBytes = 96;

    // Archived copies come second: a request that is still in a session is counted there.
    private static readonly string[] LogFolders = ["sessions", "archived_sessions"];

    /// <param name="codexHome">The Codex configuration folder.</param>
    /// <param name="now">The time of the scan. Later records do not count yet.</param>
    /// <param name="calendarTimeZone">Decides when today started.</param>
    /// <param name="cancellationToken">Stops the scan without a partial result.</param>
    /// <param name="cache">Pass the same cache every time to skip files that did not change.</param>
    /// <returns>Null when Codex has no log folder.</returns>
    public static Task<TokenCostEstimate?> ScanAsync(
        string codexHome,
        DateTimeOffset? now = null,
        TimeZoneInfo? calendarTimeZone = null,
        CancellationToken cancellationToken = default,
        LocalUsageFileCache<CodexLogFile>? cache = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codexHome);
        var window = LocalUsageScanWindow.ForToday(
            now ?? DateTimeOffset.Now,
            calendarTimeZone ?? TimeZoneInfo.Local);
        return Task.Run(
            () => Scan(codexHome, window, cache ?? new(), cancellationToken),
            cancellationToken);
    }

    private static TokenCostEstimate? Scan(
        string codexHome,
        LocalUsageScanWindow window,
        LocalUsageFileCache<CodexLogFile> cache,
        CancellationToken cancellationToken)
    {
        var folders = LogFolders
            .Select(name => Path.Combine(codexHome, name))
            .Where(Directory.Exists)
            .ToArray();
        if (folders.Length == 0)
        {
            return null;
        }

        var estimate = new TokenCostEstimate(window.Now);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var folder in folders)
        {
            var listing = LocalUsageLogFiles.ModifiedSince(folder, window.Start, cancellationToken);
            estimate = MarkIncomplete(estimate, !listing.IsComplete);
            foreach (var path in listing.Paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = cache.Read(
                    path,
                    window.Start,
                    window.Now,
                    () => Parse(path, window, cancellationToken));
                estimate = file.Requests
                    .Where(request => request.Identity is null || seen.Add(request.Identity))
                    .Aggregate(
                        MarkIncomplete(estimate, !file.IsComplete),
                        (sum, request) => sum.Include(request.Cost));
            }
        }

        return estimate;
    }

    private static TokenCostEstimate MarkIncomplete(TokenCostEstimate estimate, bool isIncomplete) =>
        isIncomplete ? estimate with { IncompleteScan = true } : estimate;

    private static LocalUsageParsedFile<CodexLogFile> Parse(
        string path,
        LocalUsageScanWindow window,
        CancellationToken cancellationToken)
    {
        var log = new SessionLog(window);
        var wasReadToEnd = LocalUsageLogReader.ForEachRecord(path, MayMatter, log.Add, cancellationToken);
        return new LocalUsageParsedFile<CodexLogFile>(
            new CodexLogFile(log.Requests, wasReadToEnd && !log.HasOnlyRunningTotals),
            FileOverheadBytes + log.Requests.Sum(request =>
                (long)RequestOverheadBytes + Encoding.UTF8.GetByteCount(request.Identity ?? string.Empty)),
            wasReadToEnd,
            log.ValidUntil);
    }

    // Prompts and tool output make most lines large, and none of those lines can match.
    private static bool MayMatter(ReadOnlyMemory<byte> line) =>
        line.Span.IndexOf("token_usage_record"u8) >= 0
        || line.Span.IndexOf("turn_context"u8) >= 0
        || line.Span.IndexOf("token_count"u8) >= 0;

    /// <summary>Collects the records of one file in the order they were written.</summary>
    private sealed class SessionLog(LocalUsageScanWindow window)
    {
        // By turn, not "the last model seen": parent and subagent records are interleaved.
        private readonly Dictionary<string, string> _modelsByTurn = new(StringComparer.Ordinal);
        private readonly HashSet<string> _identities = new(StringComparer.Ordinal);
        private readonly List<CodexLogRequest> _requests = [];
        private bool _hasRequestRecord;
        private bool _hasRunningTotal;

        public IReadOnlyList<CodexLogRequest> Requests => _requests;

        public DateTimeOffset? ValidUntil { get; private set; }

        public bool HasOnlyRunningTotals => _hasRunningTotal && !_hasRequestRecord;

        public void Add(JsonElement record)
        {
            if (LocalUsageLogReader.ReadString(record, "type") is not { } type
                || !record.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            // A turn can start before midnight and still make requests today.
            if (type == "turn_context")
            {
                RememberModel(payload);
                return;
            }

            if (ReadTimeOfToday(record) is not { } at)
            {
                return;
            }

            switch (type)
            {
                case "event_msg" when LocalUsageLogReader.ReadString(payload, "type") == "token_count":
                    _hasRunningTotal = true;
                    break;
                case "token_usage_record":
                    AddRequest(payload, at);
                    break;
            }
        }

        private void RememberModel(JsonElement payload)
        {
            if (LocalUsageLogReader.ReadString(payload, "turn_id") is not { Length: > 0 } turn)
            {
                return;
            }

            var model = LocalUsageLogReader.ReadString(payload, "model")
                ?? LocalUsageLogReader.ReadString(payload, "model_name");
            if (model is null)
            {
                _modelsByTurn.Remove(turn);
                return;
            }

            _modelsByTurn[turn] = model;
        }

        private DateTimeOffset? ReadTimeOfToday(JsonElement record)
        {
            var timestamp = LocalUsageLogReader.ReadString(record, "timestamp");
            if (LocalUsageLogReader.ReadTimestamp(timestamp) is not { } at || at < window.Start)
            {
                return null;
            }

            if (at <= window.Now)
            {
                return at;
            }

            ValidUntil = ValidUntil is { } earlier && earlier <= at ? earlier : at;
            return null;
        }

        private void AddRequest(JsonElement payload, DateTimeOffset at)
        {
            _hasRequestRecord = true;
            if (LocalUsageLogReader.ReadString(payload, "response_id") is not { Length: > 0 } identity)
            {
                _requests.Add(new CodexLogRequest(null, null));
                return;
            }

            if (!_identities.Add(identity))
            {
                return;
            }

            var turn = LocalUsageLogReader.ReadString(payload, "turn_id") ?? string.Empty;
            var model = LocalUsageLogReader.ReadString(payload, "model")
                ?? _modelsByTurn.GetValueOrDefault(turn);
            var counts = payload.TryGetProperty("usage", out var usage)
                ? PricedTokenCounts.FromCodex(usage)
                : null;
            _requests.Add(new CodexLogRequest(identity, TokenCostPricing.Cost(model, counts, at)));
        }
    }
}
