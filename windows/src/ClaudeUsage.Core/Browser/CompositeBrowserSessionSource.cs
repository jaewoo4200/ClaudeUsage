namespace ClaudeUsage.Core.Browser;

/// <summary>Sends each call to the source that owns the browser. It never tries another one.</summary>
/// <param name="sources">One source for each browser name.</param>
/// <param name="defaultLoginBrowser">Opens sign-in when the chosen browser has no profile yet.</param>
public sealed class CompositeBrowserSessionSource(
    IReadOnlyDictionary<string, IBrowserSessionSource> sources,
    string defaultLoginBrowser) : IBrowserSessionSource
{
    private readonly IReadOnlyDictionary<string, IBrowserSessionSource> _sources =
        sources ?? throw new ArgumentNullException(nameof(sources));

    public IReadOnlyList<BrowserSessionStore> Discover(string browserId) =>
        _sources.TryGetValue(browserId, out var source) ? source.Discover(browserId) : [];

    public Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool allowInteraction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        return SourceFor(store.BrowserId).ReadAsync(store, provider, allowInteraction, cancellationToken);
    }

    public void OpenLogin(BrowserSessionStore? store, BrowserSessionProvider provider, int accountIndex) =>
        SourceFor(store?.BrowserId ?? defaultLoginBrowser).OpenLogin(store, provider, accountIndex);

    private IBrowserSessionSource SourceFor(string browserId) =>
        _sources.TryGetValue(browserId, out var source)
            ? source
            : throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
}
