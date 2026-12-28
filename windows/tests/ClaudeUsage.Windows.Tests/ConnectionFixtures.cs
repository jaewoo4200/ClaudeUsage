using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Invented stores and cookies for the connection views.</summary>
internal static class ConnectionFixtures
{
    internal static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    internal static readonly string ClaudeSession =
        "sk-ant-sid-" + string.Concat(Enumerable.Repeat("fixture", 8));

    internal static readonly BrowserSessionStore FirefoxStore = new(
        BrowserNames.Firefox,
        @"C:\fixture\Profile 2",
        BrowserNames.FirefoxStoreKind,
        "Firefox Profile 2",
        @"C:\fixture\Profile 2\cookies.sqlite");

    internal static readonly BrowserSessionStore OtherStore = new(
        BrowserNames.Firefox,
        @"C:\other",
        BrowserNames.FirefoxStoreKind,
        "Firefox Other",
        @"C:\other\cookies.sqlite");

    internal static readonly BrowserSessionStore AppStore = new(
        BrowserNames.App,
        BrowserNames.AppProfile,
        BrowserNames.AppStoreKind,
        "ClaudeUsage sign-in window",
        @"C:\fixture\WebView2\gemini");

    internal static GeminiRecoverySource Approved(int accountIndex = 2) =>
        GeminiRecoverySource.Create(FirefoxStore, accountIndex, hasConsent: true, Now);

    /// <summary>For a login window that no test connects to another browser.</summary>
    internal static ClaudeSessionImport UnusedImport()
    {
        var source = new FakeConnectionSource();
        return new ClaudeSessionImport(
            source,
            new BrowserSessionImporter(source),
            (_, _) => throw new InvalidOperationException("No session check is expected."));
    }

    internal static BrowserCookieRecord Cookie(string name, string value = "fixture", string domain = "google.com") =>
        new(domain, name, "/", value, null, IsSecure: true, IsHostOnly: false);
}

/// <summary>Browser profiles and sessions as one test wants them.</summary>
internal sealed class FakeConnectionSource : IBrowserSessionSource
{
    public Func<string, IReadOnlyList<BrowserSessionStore>> OnDiscover { get; set; } = _ => [];

    public Func<BrowserSessionStore, CancellationToken, Task<IReadOnlyList<BrowserCookieRecord>>> OnRead
    {
        get;
        set;
    } = (_, _) => throw new InvalidOperationException("No session read is expected.");

    public Action OnOpenLogin { get; set; } = () => { };

    public List<string> Discovered { get; } = [];

    public List<BrowserSessionStore> Read { get; } = [];

    public List<(BrowserSessionStore? Store, BrowserSessionProvider Provider, int AccountIndex)> Logins { get; } = [];

    public IReadOnlyList<BrowserSessionStore> Discover(string browserId)
    {
        lock (Discovered)
        {
            Discovered.Add(browserId);
        }

        return OnDiscover(browserId);
    }

    public Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool allowInteraction,
        CancellationToken cancellationToken = default)
    {
        Read.Add(store);
        return OnRead(store, cancellationToken);
    }

    public void OpenLogin(BrowserSessionStore? store, BrowserSessionProvider provider, int accountIndex)
    {
        Logins.Add((store, provider, accountIndex));
        OnOpenLogin();
    }

    public void ReturnCookies(params BrowserCookieRecord[] cookies) =>
        OnRead = (_, _) => Task.FromResult<IReadOnlyList<BrowserCookieRecord>>(cookies);
}

/// <summary>A sign-in window that never opens.</summary>
internal sealed class FakeGeminiSignIn : IGeminiSignIn
{
    public event EventHandler? SignedIn;

    public List<Uri> Opened { get; } = [];

    public int CloseCount { get; private set; }

    public IReadOnlyList<BrowserCookieRecord>? Cookies { get; set; }

    public void Open(Uri page) => Opened.Add(page);

    public Task<IReadOnlyList<BrowserCookieRecord>?> ReadCookiesAsync() => Task.FromResult(Cookies);

    public Task CloseAsync()
    {
        CloseCount++;
        return Task.CompletedTask;
    }

    public void CompleteSignIn() => SignedIn?.Invoke(this, EventArgs.Empty);
}

/// <summary>Keeps the Claude session in memory and can refuse to save it.</summary>
internal sealed class MemoryClaudeCookieStore : IClaudeCookieStore
{
    public string? Saved { get; private set; }

    public int SaveCount { get; private set; }

    public Exception? SaveFailure { get; set; }

    public Task<string?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Saved);

    public Task SaveAsync(string cookieHeader, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (SaveFailure is not null)
        {
            return Task.FromException(SaveFailure);
        }

        SaveCount++;
        Saved = cookieHeader;
        return Task.CompletedTask;
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        Saved = null;
        return Task.CompletedTask;
    }

    public Task<bool> ClearIfMatchesAsync(
        string expectedCookieHeader,
        CancellationToken cancellationToken = default)
    {
        var isMatch = Saved == expectedCookieHeader;
        Saved = isMatch ? null : Saved;
        return Task.FromResult(isMatch);
    }
}

/// <summary>Records what a view asked of the Gemini connection.</summary>
internal sealed class FakeGeminiConnection : IGeminiConnection
{
    public event EventHandler? Changed;

    public GeminiRecoverySource? RecoverySource { get; set; }

    public string? RecoveryAttemptSummary { get; set; }

    public string? RefreshFailureSummary { get; set; }

    public bool CanRemoveSession { get; set; } = true;

    public List<(string Header, int AccountIndex, GeminiRecoverySource? Source)> Connected { get; } = [];

    public List<string> Calls { get; } = [];

    public Func<CancellationToken, Task> OnConnect { get; set; } = _ => Task.CompletedTask;

    public async Task ConnectAsync(
        string cookieHeader,
        int accountIndex,
        GeminiRecoverySource? recoverySource,
        CancellationToken cancellationToken = default)
    {
        await OnConnect(cancellationToken);
        Connected.Add((cookieHeader, accountIndex, recoverySource));
        RecoverySource = recoverySource;
        NotifyChanged();
    }

    public void DisableRecovery()
    {
        Calls.Add("disable");
        RecoverySource = null;
        NotifyChanged();
    }

    public bool Disconnect()
    {
        Calls.Add("disconnect");
        RecoverySource = null;
        NotifyChanged();
        return CanRemoveSession;
    }

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
