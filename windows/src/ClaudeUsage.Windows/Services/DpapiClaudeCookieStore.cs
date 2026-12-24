namespace ClaudeUsage.Windows.Services;

/// <summary>The Claude session. File name and entropy must stay as they are, or users are signed out.</summary>
public sealed class DpapiClaudeCookieStore : IClaudeCookieStore
{
    private const string Entropy = "ClaudeUsage.Windows/claude.ai-cookie/v1";

    private readonly DpapiSecretStore _store;

    public DpapiClaudeCookieStore(string? storagePath = null) =>
        _store = new DpapiSecretStore(
            storagePath ?? DpapiSecretStore.DefaultPath("claude-session.dat"),
            Entropy,
            ValidateCookieHeader);

    public string StoragePath => _store.StoragePath;

    public Task<string?> LoadAsync(CancellationToken cancellationToken = default) =>
        _store.LoadAsync(cancellationToken);

    public Task SaveAsync(string cookieHeader, CancellationToken cancellationToken = default) =>
        _store.SaveAsync(cookieHeader, cancellationToken);

    public Task ClearAsync(CancellationToken cancellationToken = default) =>
        _store.ClearAsync(cancellationToken);

    public Task<bool> ClearIfMatchesAsync(
        string expectedCookieHeader,
        CancellationToken cancellationToken = default) =>
        _store.ClearIfMatchesAsync(expectedCookieHeader, cancellationToken);

    private static void ValidateCookieHeader(string cookieHeader)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cookieHeader);
        if (cookieHeader.Contains('\r') || cookieHeader.Contains('\n'))
        {
            throw new ArgumentException(
                "The Claude cookie header contains an invalid line break.",
                nameof(cookieHeader));
        }
    }
}
