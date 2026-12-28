using System.IO;
using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>Firefox profiles of this Windows user. Firefox is the only browser read from disk.</summary>
internal sealed class FirefoxSessionSource(
    FirefoxProfileCatalog catalog,
    FirefoxCookieReader reader,
    FirefoxLauncher launcher) : IBrowserSessionSource
{
    public IReadOnlyList<BrowserSessionStore> Discover(string browserId) =>
        browserId == BrowserNames.Firefox ? catalog.Discover() : [];

    public Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool allowInteraction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!IsFirefoxStore(store))
        {
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        }

        var scope = BrowserSessionScope.For(provider);
        return Task.Run(
            () => reader.ReadAsync(store.DatabasePath, scope, cancellationToken),
            cancellationToken);
    }

    /// <summary>A profile that is no longer listed opens Firefox without choosing one.</summary>
    public void OpenLogin(BrowserSessionStore? store, BrowserSessionProvider provider, int accountIndex) =>
        launcher.Open(
            store is null ? null : catalog.FindName(store.ProfileId),
            BrowserSessionScope.LoginUri(provider, accountIndex));

    /// <summary>A stored approval names the profile folder and the cookie file directly inside it.</summary>
    private static bool IsFirefoxStore(BrowserSessionStore store) =>
        store.BrowserId == BrowserNames.Firefox
        && store.StoreKind == BrowserNames.FirefoxStoreKind
        && FirefoxProfileList.IsLocalAbsolutePath(store.ProfileId)
        && string.Equals(
            store.DatabasePath,
            Path.Combine(store.ProfileId, FirefoxProfileCatalog.CookieFileName),
            StringComparison.OrdinalIgnoreCase);
}
