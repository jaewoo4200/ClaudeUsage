namespace ClaudeUsage.Core.Browser;

/// <summary>
/// Turns the cookies of one store into the Cookie header for one service, ported from the macOS
/// <c>BrowserSessionImporter.header</c>. It is a pure function and never picks between accounts.
/// </summary>
public static class BrowserCookieHeader
{
    private const int MaximumValueLength = 16_384;

    /// <exception cref="BrowserSessionException">
    /// There is no usable session, or the store holds two different values for one name.
    /// </exception>
    public static string Build(
        IEnumerable<BrowserCookieRecord> records,
        BrowserSessionProvider provider,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(records);
        var scope = BrowserSessionScope.For(provider);
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var record in records.Where(record => IsUsable(record, scope, now)))
        {
            if (!values.TryAdd(record.Name, record.Value) && values[record.Name] != record.Value)
            {
                throw new BrowserSessionException(BrowserSessionError.Ambiguous);
            }
        }

        if (provider == BrowserSessionProvider.Claude
            && (!values.TryGetValue("sessionKey", out var sessionKey)
                || BrowserManualSession.ToCookieHeader(provider, sessionKey) is null))
        {
            throw new BrowserSessionException(BrowserSessionError.NoSession);
        }

        var header = string.Join("; ", values.Select(pair => $"{pair.Key}={pair.Value}"));
        return provider == BrowserSessionProvider.Claude
            ? header
            : BrowserManualSession.ToCookieHeader(provider, header)
                ?? throw new BrowserSessionException(BrowserSessionError.NoSession);
    }

    private static bool IsUsable(BrowserCookieRecord record, BrowserSessionScope scope, DateTimeOffset now) =>
        scope.CookieNames.Contains(record.Name)
        && MatchesHost(record, scope)
        && (record.Expires is not { } expires || expires > now)
        && MatchesPath(record.Path, scope.RequestUri.AbsolutePath)
        && IsSafeValue(record.Value);

    private static bool MatchesHost(BrowserCookieRecord record, BrowserSessionScope scope)
    {
        var domain = record.Domain.ToLowerInvariant().Trim('.');
        var host = scope.RequestUri.Host;
        return scope.CookieDomains.Contains(domain, StringComparer.Ordinal)
            && (domain == host
                || (!record.IsHostOnly && host.EndsWith("." + domain, StringComparison.Ordinal)));
    }

    private static bool MatchesPath(string cookiePath, string requestPath) =>
        cookiePath.StartsWith('/')
        && (requestPath == cookiePath
            || requestPath.StartsWith(
                cookiePath.EndsWith('/') ? cookiePath : cookiePath + "/",
                StringComparison.Ordinal));

    /// <summary>Visible ASCII without the characters that would end or quote a header value.</summary>
    private static bool IsSafeValue(string value) =>
        value.Length is > 0 and <= MaximumValueLength
        && value.All(character => character is > ' ' and <= '~' and not (';' or ',' or '"' or '\\'));
}
