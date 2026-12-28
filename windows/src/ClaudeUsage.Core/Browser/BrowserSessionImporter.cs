namespace ClaudeUsage.Core.Browser;

/// <summary>
/// Reads one store the user picked and approved. Unknown failures become
/// <see cref="BrowserSessionError.Unreadable"/>, so no store detail reaches the screen.
/// </summary>
public sealed class BrowserSessionImporter(IBrowserSessionSource source, TimeProvider? time = null)
    : IBrowserSessionImporter
{
    private readonly IBrowserSessionSource _source =
        source ?? throw new ArgumentNullException(nameof(source));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<string> ReadCookieHeaderAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool hasConsent,
        bool allowInteraction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!hasConsent)
        {
            throw new BrowserSessionException(BrowserSessionError.ConsentRequired);
        }

        if (!BrowserSessionScope.For(provider).BrowserIds.Contains(store.BrowserId, StringComparer.Ordinal))
        {
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        }

        // A store without a concrete path could make a reader search other profiles.
        if (string.IsNullOrWhiteSpace(store.DatabasePath))
        {
            throw new BrowserSessionException(BrowserSessionError.AccessDenied);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var records = await _source.ReadAsync(store, provider, allowInteraction, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return BrowserCookieHeader.Build(records, provider, _time.GetUtcNow());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is not BrowserSessionException)
        {
            throw new BrowserSessionException(BrowserSessionError.Unreadable, exception);
        }
    }
}
