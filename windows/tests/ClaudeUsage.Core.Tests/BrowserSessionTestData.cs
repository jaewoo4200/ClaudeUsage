using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Core.Tests;

/// <summary>Invented stores and cookies. No value here belongs to a real account.</summary>
internal static class BrowserSessionTestData
{
    internal static readonly string ClaudeSession =
        "sk-ant-sid-" + string.Concat(Enumerable.Repeat("fixture", 8));

    internal static readonly BrowserSessionStore Store = new(
        "firefox",
        @"C:\fixture\Profile 2",
        "firefox",
        "Firefox Profile 2",
        @"C:\fixture\Profile 2\cookies.sqlite");

    internal static BrowserCookieRecord Cookie(
        string name,
        string value = "fixture",
        string domain = "google.com",
        string path = "/",
        bool isHostOnly = false,
        DateTimeOffset? expires = null) =>
        new(domain, name, path, value, expires, IsSecure: true, isHostOnly);
}

/// <summary>A source whose answers and refusals are set by one test.</summary>
internal sealed class FakeBrowserSessionSource : IBrowserSessionSource
{
    public Func<string, IReadOnlyList<BrowserSessionStore>> OnDiscover { get; init; } =
        _ => throw new InvalidOperationException("No discovery is expected.");

    public Func<BrowserSessionStore, BrowserSessionProvider, bool, IReadOnlyList<BrowserCookieRecord>> OnRead
    {
        get;
        init;
    } = (_, _, _) => throw new InvalidOperationException("No read is expected.");

    public List<(BrowserSessionStore? Store, BrowserSessionProvider Provider, int AccountIndex)> Logins { get; } = [];

    public int ReadCount { get; private set; }

    public IReadOnlyList<BrowserSessionStore> Discover(string browserId) => OnDiscover(browserId);

    public Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool allowInteraction,
        CancellationToken cancellationToken = default)
    {
        ReadCount++;
        return Task.FromResult(OnRead(store, provider, allowInteraction));
    }

    public void OpenLogin(BrowserSessionStore? store, BrowserSessionProvider provider, int accountIndex) =>
        Logins.Add((store, provider, accountIndex));
}
