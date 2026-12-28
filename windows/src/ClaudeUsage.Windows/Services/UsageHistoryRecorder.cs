using System.Diagnostics;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>Writes samples to <see cref="UsageHistoryStore"/> while the user keeps history on.</summary>
/// <remarks>
/// Saving rewrites and flushes the whole file, so it runs off the caller's thread.
/// <see cref="UsageHistoryStore.Changed"/> is therefore raised on a background thread.
/// </remarks>
public sealed class UsageHistoryRecorder : IUsageHistoryRecorder
{
    private volatile bool _isEnabled;

    public UsageHistoryRecorder(UsageHistoryStore store)
    {
        Store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public UsageHistoryStore Store { get; }

    public void SetEnabled(bool enabled) => _isEnabled = enabled;

    public async Task RecordAsync(
        UsageHistorySnapshot snapshot,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isEnabled)
        {
            return;
        }

        await Task.Run(() => Record(snapshot, now), cancellationToken).ConfigureAwait(false);
    }

    private void Record(UsageHistorySnapshot snapshot, DateTimeOffset now)
    {
        // The user may have turned history off while this was waiting for a thread.
        if (!_isEnabled || !Store.Record(snapshot, now))
        {
            return;
        }

        if (Store.LastPersistenceError is { } error)
        {
            Debug.WriteLine($"Usage history could not be saved: {error.GetType().Name}");
        }
    }
}
