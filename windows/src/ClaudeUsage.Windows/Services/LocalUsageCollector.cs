using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Scans the Claude Code and Codex logs side by side, each with its own five-minute limit.
/// A cancelled scan is forgotten, so the next refresh starts it again.
/// </summary>
public sealed class LocalUsageCollector : ILocalUsageCollector
{
    public static readonly TimeSpan DefaultScanInterval = TimeSpan.FromMinutes(5);

    private readonly ThrottledScan<ClaudeLocalTokenUsage> _claude;
    private readonly ThrottledScan<TokenCostEstimate> _codex;

    /// <param name="claude">Reads the Claude Code logs.</param>
    /// <param name="codex">Reads the Codex logs.</param>
    /// <param name="time">Its time zone, read at every use, decides when a new day starts.</param>
    /// <param name="scanInterval">The shortest time between two scans on the same day.</param>
    public LocalUsageCollector(
        IClaudeLocalTokenUsageService claude,
        ICodexLocalCostService codex,
        TimeProvider? time = null,
        TimeSpan? scanInterval = null)
    {
        ArgumentNullException.ThrowIfNull(claude);
        ArgumentNullException.ThrowIfNull(codex);
        var interval = scanInterval ?? DefaultScanInterval;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero, nameof(scanInterval));
        time ??= TimeProvider.System;
        _claude = new((now, cancellationToken) => claude.FetchAsync(now, cancellationToken), time, interval);
        _codex = new((now, cancellationToken) => codex.FetchAsync(now, cancellationToken), time, interval);
    }

    public async Task<LocalUsageReading> CollectAsync(
        bool includeClaude,
        bool includeCodex,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var claude = _claude.ReadAsync(includeClaude, now, cancellationToken);
        var codex = _codex.ReadAsync(includeCodex, now, cancellationToken);
        await Task.WhenAll(claude, codex).ConfigureAwait(false);
        return new LocalUsageReading(await claude.ConfigureAwait(false), await codex.ConfigureAwait(false));
    }

    private sealed class ThrottledScan<T>(
        Func<DateTimeOffset, CancellationToken, Task<T?>> scan,
        TimeProvider time,
        TimeSpan interval)
        where T : class
    {
        private volatile Result? _last;

        public async Task<T?> ReadAsync(
            bool isIncluded,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            if (!isIncluded)
            {
                _last = null;
                return null;
            }

            if (_last is { } last && IsFresh(last, now))
            {
                return last.Value;
            }

            var value = await scan(now, cancellationToken).ConfigureAwait(false);

            // The source may have been turned off, or a newer refresh may have taken over.
            cancellationToken.ThrowIfCancellationRequested();
            _last = new Result(now, value);
            return value;
        }

        // A clock that was set back makes the last scan look like the future: scan again.
        private bool IsFresh(Result last, DateTimeOffset now) =>
            now >= last.ScannedAt
            && now - last.ScannedAt < interval
            && LocalDay.Of(last.ScannedAt, time.LocalTimeZone) == LocalDay.Of(now, time.LocalTimeZone);

        private sealed record Result(DateTimeOffset ScannedAt, T? Value);
    }
}
