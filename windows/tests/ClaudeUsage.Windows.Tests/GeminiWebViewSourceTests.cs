using System.IO;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Tests;

public sealed class GeminiWebViewSourceTests : IDisposable
{
    private static readonly IReadOnlyList<BrowserCookieRecord> Cookies =
        [new(".google.com", "SID", "/", "fixture", null, true, false)];

    private readonly TemporaryFolder _folder = new();
    private readonly GeminiWebViewProfile _profile;
    private readonly FakeGeminiSignIn _signIn = new();
    private readonly List<string> _pages = [];

    public GeminiWebViewSourceTests() =>
        _profile = new GeminiWebViewProfile(
            _folder.PathOf("gemini"),
            _ => Task.FromException<CoreWebView2Environment>(
                new InvalidOperationException("No browser starts in this test.")));

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void TheSignInWindowIsAlwaysOfferedWithoutTouchingTheProfile()
    {
        var store = Assert.Single(Source().Discover("claudeusage"));

        Assert.Equal(
            new BrowserSessionStore("claudeusage", "gemini", "webview2", "Fixture window", _profile.Folder),
            store);
        Assert.Empty(Source().Discover("firefox"));
        Assert.False(_profile.Exists);
    }

    [Fact]
    public async Task WithoutAProfileThereIsNoSessionAndNoBrowserStarts()
    {
        Assert.Equal(BrowserSessionError.NoSession, await FailureAsync(Store()));
        Assert.Empty(_pages);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task OnlyABackgroundReadLoadsThePage(bool allowInteraction, int expectedNavigations)
    {
        Directory.CreateDirectory(_profile.Folder);

        var cookies = await Source().ReadAsync(Store(), BrowserSessionProvider.Gemini, allowInteraction);

        Assert.Equal(Cookies, cookies);
        Assert.Equal(expectedNavigations, _pages.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnOpenWindowIsReadInsteadOfASecondBrowser(bool allowInteraction)
    {
        Directory.CreateDirectory(_profile.Folder);
        _signIn.Cookies = [];

        var cookies = await Source().ReadAsync(Store(), BrowserSessionProvider.Gemini, allowInteraction);

        Assert.Empty(cookies);
        Assert.Empty(_pages);
    }

    [Fact]
    public async Task AnotherServiceOrFolderIsRefused()
    {
        Directory.CreateDirectory(_profile.Folder);

        Assert.Equal(
            BrowserSessionError.BrowserUnavailable,
            await FailureAsync(Store() with { DatabasePath = @"C:\elsewhere" }));
        Assert.Equal(
            BrowserSessionError.BrowserUnavailable,
            await FailureAsync(Store() with { ProfileId = "other" }));
        Assert.Equal(
            BrowserSessionError.BrowserUnavailable,
            await FailureAsync(Store(), BrowserSessionProvider.Claude));
    }

    [Fact]
    public void SigningInOpensTheUsagePageOfTheAccount()
    {
        Source().OpenLogin(Store(), BrowserSessionProvider.Gemini, 4);

        Assert.Equal([new Uri("https://gemini.google.com/usage?authuser=4")], _signIn.Opened);
        Assert.Throws<BrowserSessionException>(() =>
            Source().OpenLogin(Store(), BrowserSessionProvider.Claude, 0));
    }

    [Fact]
    public async Task AProfileIsKeptOnlyWhileAnApprovalCoversIt()
    {
        Directory.CreateDirectory(Path.Combine(_profile.Folder, "Default"));
        Assert.True(_profile.Keep());

        Assert.True(await _profile.DeleteUnlessKeptAsync());
        Assert.True(_profile.Exists);

        Assert.True(await _profile.DeleteAsync());
        Assert.False(_profile.Exists);

        Directory.CreateDirectory(_profile.Folder);
        Assert.True(await _profile.DeleteUnlessKeptAsync());
        Assert.False(_profile.Exists);
    }

    [Fact]
    public async Task DeletingWaitsForTheRunningRead()
    {
        Directory.CreateDirectory(_profile.Folder);
        var lease = await _profile.AcquireAsync(CancellationToken.None);

        var deleting = _profile.DeleteAsync();
        await Task.Delay(50);
        Assert.False(deleting.IsCompleted);
        Assert.True(_profile.Exists);
        lease.Dispose();
        lease.Dispose();

        Assert.True(await deleting);
        Assert.False(_profile.Exists);
    }

    [Theory]
    [InlineData("SID", "fixture", "AlreadySignedIn")]
    [InlineData("SID", "other", "JustSignedIn")]
    [InlineData("__Secure-1PSIDTS", "fixture", "SignedOut")]
    public void OnlyANewLongLivedSessionCountsAsANewSignIn(string name, string value, string expected)
    {
        var tracker = new GeminiSignInTracker(Cookies, TimeProvider.System);

        var state = tracker.Observe(
        [
            new(".google.com", name, "/", value, null, true, false),
            new(".google.com", "SIDCC", "/", Guid.NewGuid().ToString("N"), null, true, false),
        ]);

        Assert.Equal(expected, state.ToString());
    }

    private GeminiWebViewSource Source() => new(
        _profile,
        _signIn,
        new GeminiSilentRenewal(
            _ => Task.FromResult<IGeminiHiddenPage>(new FakePage(_pages)),
            new AlwaysLaterTimeProvider()),
        read => read(),
        () => "Fixture window");

    private BrowserSessionStore Store() => Source().Discover("claudeusage")[0];

    private async Task<BrowserSessionError> FailureAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider = BrowserSessionProvider.Gemini) =>
        (await Assert.ThrowsAsync<BrowserSessionException>(() =>
            Source().ReadAsync(store, provider, allowInteraction: true))).Error;

    private sealed class FakePage(List<string> pages) : IGeminiHiddenPage
    {
        public Task<IReadOnlyList<BrowserCookieRecord>> ReadCookiesAsync() => Task.FromResult(Cookies);

        public Task<string> NavigateAsync(Uri page, CancellationToken cancellationToken)
        {
            pages.Add(page.AbsoluteUri);
            return Task.FromResult(page.AbsoluteUri);
        }

        public void Dispose()
        {
        }
    }

    /// <summary>Every look at the clock is ten seconds later, so waiting loops end at once.</summary>
    private sealed class AlwaysLaterTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now += TimeSpan.FromSeconds(10);
    }
}
