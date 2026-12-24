using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>The visible sign-in window, as the session source sees it.</summary>
internal interface IGeminiSignIn
{
    /// <summary>Raised after the user signed in and the window closed itself.</summary>
    event EventHandler? SignedIn;

    /// <summary>Shows the page. A window that is already open is reused.</summary>
    void Open(Uri page);

    /// <summary>Reads the open window's cookies. Null when no window is open.</summary>
    Task<IReadOnlyList<BrowserCookieRecord>?> ReadCookiesAsync();

    /// <summary>Closes the window and waits until it released the browser profile.</summary>
    Task CloseAsync();
}

/// <summary>Runs a read on the thread that owns WebView2.</summary>
internal delegate Task<IReadOnlyList<BrowserCookieRecord>> UiThreadRead(
    Func<Task<IReadOnlyList<BrowserCookieRecord>>> read);

/// <summary>
/// The app's own sign-in window as a browser. An interactive read takes what the user just signed
/// in to; a background read renews it silently.
/// </summary>
internal sealed class GeminiWebViewSource(
    GeminiWebViewProfile profile,
    IGeminiSignIn signIn,
    GeminiSilentRenewal renewal,
    UiThreadRead onUiThread,
    Func<string> label) : IBrowserSessionSource
{
    /// <summary>The window is always offered. Whether anyone signed in shows when connecting.</summary>
    public IReadOnlyList<BrowserSessionStore> Discover(string browserId) =>
        browserId == BrowserNames.App
            ? [new BrowserSessionStore(
                BrowserNames.App,
                BrowserNames.AppProfile,
                BrowserNames.AppStoreKind,
                label(),
                profile.Folder)]
            : [];

    public Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool allowInteraction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!IsOwnStore(store, provider))
        {
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        }

        return onUiThread(async () =>
        {
            if (await signIn.ReadCookiesAsync() is { } open)
            {
                return open;
            }

            if (!profile.Exists)
            {
                throw new BrowserSessionException(BrowserSessionError.NoSession);
            }

            return allowInteraction
                ? await renewal.ReadStoredAsync(cancellationToken)
                : await renewal.RenewAsync(cancellationToken);
        });
    }

    public void OpenLogin(BrowserSessionStore? store, BrowserSessionProvider provider, int accountIndex)
    {
        if (provider != BrowserSessionProvider.Gemini)
        {
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        }

        signIn.Open(BrowserSessionScope.LoginUri(provider, accountIndex));
    }

    private bool IsOwnStore(BrowserSessionStore store, BrowserSessionProvider provider) =>
        provider == BrowserSessionProvider.Gemini
        && store.BrowserId == BrowserNames.App
        && store.ProfileId == BrowserNames.AppProfile
        && store.StoreKind == BrowserNames.AppStoreKind
        && string.Equals(store.DatabasePath, profile.Folder, StringComparison.OrdinalIgnoreCase);
}
