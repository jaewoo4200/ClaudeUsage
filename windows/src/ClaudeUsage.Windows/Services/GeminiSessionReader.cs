using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;

namespace ClaudeUsage.Windows.Services;

/// <summary>The browser read did not deliver in time, or could not start.</summary>
internal sealed class GeminiSessionReadException(GeminiRecoveryOutcome outcome)
    : Exception($"Gemini session read failed: {outcome}.")
{
    public GeminiRecoveryOutcome Outcome { get; } = outcome;
}

/// <summary>
/// Lets one approved browser read run at a time. Waiting for it can end early, but a read that
/// does not return keeps the slot, so stuck reads never pile up.
/// </summary>
/// <remarks>Used from the UI thread only.</remarks>
internal sealed class GeminiSessionReader(
    IBrowserSessionImporter importer,
    TimeProvider time,
    TimeSpan? timeout)
{
    private static readonly TimeSpan FileTimeout = TimeSpan.FromSeconds(10);

    /// <summary>The sign-in window's store needs a browser start and a page load.</summary>
    private static readonly TimeSpan SignInWindowTimeout = TimeSpan.FromSeconds(30);

    private bool _isReading;
    private CancellationTokenSource? _waiter;

    /// <exception cref="GeminiSessionReadException">Too slow, or the previous read still runs.</exception>
    /// <exception cref="BrowserSessionException">The approved store cannot be used.</exception>
    public async Task<string> ReadAsync(
        GeminiRecoverySource source,
        CancellationToken cancellationToken)
    {
        if (_isReading)
        {
            throw new GeminiSessionReadException(GeminiRecoveryOutcome.ReaderBusy);
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var waiter = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _waiter = waiter;

        // Not disposed here: the read may outlive this call.
        var reading = new CancellationTokenSource();
        var read = RunAsync(source, reading.Token);
        try
        {
            return await read.WaitAsync(timeout ?? TimeoutOf(source), time, waiter.Token);
        }
        catch (TimeoutException) when (!read.IsFaulted)
        {
            Abandon(read, reading);
            throw new GeminiSessionReadException(GeminiRecoveryOutcome.TimedOut);
        }
        catch (OperationCanceledException) when (waiter.IsCancellationRequested)
        {
            Abandon(read, reading);
            throw;
        }
        finally
        {
            _waiter = null;
        }
    }

    /// <summary>Stops waiting at once. The result of the running read is thrown away.</summary>
    public void CancelWaiting() => _waiter?.Cancel();

    internal static TimeSpan TimeoutOf(GeminiRecoverySource source) =>
        source.StoreKind == GeminiRecoverySource.SignInWindowStoreKind
            ? SignInWindowTimeout
            : FileTimeout;

    private async Task<string> RunAsync(GeminiRecoverySource source, CancellationToken cancellationToken)
    {
        _isReading = true;
        try
        {
            return await importer.ReadCookieHeaderAsync(
                source.Store,
                BrowserSessionProvider.Gemini,
                hasConsent: true,
                allowInteraction: false,
                cancellationToken);
        }
        finally
        {
            _isReading = false;
        }
    }

    private static void Abandon(Task read, CancellationTokenSource reading)
    {
        // Nobody waits any more, so a later failure is looked at here and dropped.
        _ = read.ContinueWith(
            static finished => _ = finished.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        reading.Cancel();
    }
}
