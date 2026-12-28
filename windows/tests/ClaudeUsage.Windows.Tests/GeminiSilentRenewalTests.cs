using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class GeminiSilentRenewalTests
{
    private const string UsagePage = "https://gemini.google.com/usage";

    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task ItReturnsAsSoonAsTheShortLivedCookieChanges()
    {
        var page = new FakePage(UsagePage, reads => reads <= 3 ? "old" : "new");

        var reading = Renewal(page).RenewAsync(CancellationToken.None);
        Assert.False(reading.IsCompleted);
        _time.Advance(GeminiSilentRenewal.PollInterval);
        Assert.False(reading.IsCompleted);
        _time.Advance(GeminiSilentRenewal.PollInterval);
        var cookies = await reading;

        Assert.Equal("new", cookies.Single(cookie => cookie.Name == "__Secure-1PSIDTS").Value);
        Assert.Equal([new Uri(UsagePage)], page.Navigations);
        Assert.True(page.IsDisposed);
    }

    [Fact]
    public async Task ItReturnsTheUnchangedSessionWhenTheWindowEnds()
    {
        var page = new FakePage(UsagePage, _ => "old");

        var reading = Renewal(page).RenewAsync(CancellationToken.None);
        for (var elapsed = TimeSpan.Zero;
             elapsed < GeminiSilentRenewal.RenewalWindow;
             elapsed += GeminiSilentRenewal.PollInterval)
        {
            Assert.False(reading.IsCompleted);
            _time.Advance(GeminiSilentRenewal.PollInterval);
        }

        Assert.Contains(await reading, cookie => cookie.Name == "SID");
        Assert.True(page.IsDisposed);
    }

    [Theory]
    [InlineData("https://accounts.google.com/ServiceLogin")]
    [InlineData("https://myaccount.google.com/")]
    [InlineData("http://gemini.google.com/usage")]
    public async Task APageThatNeedsTheUserMeansThereIsNoSession(string finalPage)
    {
        var page = new FakePage(finalPage, _ => "old");

        var exception = await Assert.ThrowsAsync<BrowserSessionException>(() =>
            Renewal(page).RenewAsync(CancellationToken.None));

        Assert.Equal(BrowserSessionError.NoSession, exception.Error);
        Assert.Single(page.Navigations);
        Assert.True(page.IsDisposed);
    }

    [Fact]
    public async Task APageThatNeverLoadsEndsAfterTheTimeout()
    {
        var page = new FakePage(finalPage: null, _ => "old");

        var reading = Renewal(page).RenewAsync(CancellationToken.None);
        Assert.False(reading.IsCompleted);
        _time.Advance(GeminiSilentRenewal.TotalTimeout);

        var exception = await Assert.ThrowsAsync<BrowserSessionException>(() => reading);
        Assert.Equal(BrowserSessionError.Unreadable, exception.Error);
        Assert.True(page.IsDisposed);
    }

    [Fact]
    public async Task CancellingClosesThePage()
    {
        using var cancellation = new CancellationTokenSource();
        var page = new FakePage(finalPage: null, _ => "old");

        var reading = Renewal(page).RenewAsync(cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);
        Assert.True(page.IsDisposed);
    }

    [Fact]
    public async Task ReadingTheStoredSessionLoadsNoPage()
    {
        var page = new FakePage(UsagePage, _ => "stored");

        var cookies = await Renewal(page).ReadStoredAsync(CancellationToken.None);

        Assert.Equal(2, cookies.Count);
        Assert.Empty(page.Navigations);
        Assert.True(page.IsDisposed);
    }

    private GeminiSilentRenewal Renewal(IGeminiHiddenPage page) => new(_ => Task.FromResult(page), _time);

    private sealed class FakePage(string? finalPage, Func<int, string> valueAt) : IGeminiHiddenPage
    {
        private int _reads;

        public List<Uri> Navigations { get; } = [];

        public bool IsDisposed { get; private set; }

        public Task<IReadOnlyList<BrowserCookieRecord>> ReadCookiesAsync()
        {
            _reads++;
            return Task.FromResult<IReadOnlyList<BrowserCookieRecord>>(
            [
                new(".google.com", "SID", "/", "fixture", null, true, false),
                new(".google.com", "__Secure-1PSIDTS", "/", valueAt(_reads), null, true, false),
            ]);
        }

        public Task<string> NavigateAsync(Uri page, CancellationToken cancellationToken)
        {
            Navigations.Add(page);
            return finalPage is null
                ? new TaskCompletionSource<string>().Task.WaitAsync(cancellationToken)
                : Task.FromResult(finalPage);
        }

        public void Dispose() => IsDisposed = true;
    }
}
