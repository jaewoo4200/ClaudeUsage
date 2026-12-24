namespace ClaudeUsage.Core.Browser;

/// <summary>The service a browser session is read for.</summary>
public enum BrowserSessionProvider
{
    Claude,
    Gemini,
}

/// <summary>One cookie store the user can pick. Listing stores never reads a cookie.</summary>
/// <param name="BrowserId"><c>firefox</c>, or <c>claudeusage</c> for the app's own sign-in window.</param>
/// <param name="ProfileId">Identifies the profile inside the browser.</param>
/// <param name="StoreKind"><c>firefox</c> or <c>webview2</c>.</param>
/// <param name="Label">Shown to the user and not part of the identity.</param>
/// <param name="DatabasePath">Absolute path of the store.</param>
public sealed record BrowserSessionStore(
    string BrowserId,
    string ProfileId,
    string StoreKind,
    string Label,
    string DatabasePath);

public sealed record BrowserCookieRecord(
    string Domain,
    string Name,
    string Path,
    string Value,
    DateTimeOffset? Expires,
    bool IsSecure,
    bool IsHostOnly);

public enum BrowserSessionError
{
    ConsentRequired,
    NoSession,
    AccessDenied,
    Unreadable,
    Ambiguous,
    BrowserUnavailable,
}

/// <summary>Never put a cookie, a path or raw exception text into the message.</summary>
public sealed class BrowserSessionException(BrowserSessionError error, Exception? innerException = null)
    : Exception($"Browser session failed: {error}.", innerException)
{
    public BrowserSessionError Error { get; } = error;
}

/// <summary>Finds stores and reads one of them. It never falls back to another store.</summary>
public interface IBrowserSessionSource
{
    IReadOnlyList<BrowserSessionStore> Discover(string browserId);

    /// <exception cref="BrowserSessionException">The chosen store cannot be used.</exception>
    Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool allowInteraction,
        CancellationToken cancellationToken = default);

    /// <summary>Opens the service's sign-in page in the chosen browser profile.</summary>
    void OpenLogin(BrowserSessionStore? store, BrowserSessionProvider provider, int accountIndex);
}

/// <summary>Turns one approved store into a Cookie header that holds only the needed names.</summary>
public interface IBrowserSessionImporter
{
    /// <exception cref="BrowserSessionException">Consent, access or content is missing.</exception>
    Task<string> ReadCookieHeaderAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool hasConsent,
        bool allowInteraction,
        CancellationToken cancellationToken = default);
}
