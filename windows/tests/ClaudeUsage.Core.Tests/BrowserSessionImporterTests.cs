using ClaudeUsage.Core.Browser;
using static ClaudeUsage.Core.Tests.BrowserSessionTestData;

namespace ClaudeUsage.Core.Tests;

public sealed class BrowserSessionImporterTests
{
    [Fact]
    public async Task ConsentIsRequiredBeforeAnyStoreIsRead()
    {
        var source = new FakeBrowserSessionSource();
        var importer = new BrowserSessionImporter(source);

        var error = await FailureAsync(importer, Store, BrowserSessionProvider.Gemini, hasConsent: false);

        Assert.Equal(BrowserSessionError.ConsentRequired, error);
        Assert.Equal(0, source.ReadCount);
    }

    [Fact]
    public async Task OnlyTheSelectedStoreIsReadAndUnrelatedCookiesAreDropped()
    {
        var source = new FakeBrowserSessionSource
        {
            OnRead = (store, provider, _) =>
            {
                Assert.Same(Store, store);
                Assert.Equal(BrowserSessionProvider.Gemini, provider);
                return [Cookie("SID"), Cookie("analytics", "discard")];
            },
        };

        var header = await new BrowserSessionImporter(source).ReadCookieHeaderAsync(
            Store, BrowserSessionProvider.Gemini, hasConsent: true, allowInteraction: true);

        Assert.Equal("SID=fixture", header);
        Assert.Equal(1, source.ReadCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task AStoreWithoutAConcretePathIsNeverRead(string databasePath)
    {
        var source = new FakeBrowserSessionSource();

        var error = await FailureAsync(
            new BrowserSessionImporter(source),
            Store with { DatabasePath = databasePath },
            BrowserSessionProvider.Gemini);

        Assert.Equal(BrowserSessionError.AccessDenied, error);
        Assert.Equal(0, source.ReadCount);
    }

    [Theory]
    [InlineData("chrome", BrowserSessionProvider.Gemini)]
    [InlineData("claudeusage", BrowserSessionProvider.Claude)]
    public async Task ABrowserTheServiceDoesNotOfferIsRefusedWithoutARead(
        string browserId,
        BrowserSessionProvider provider)
    {
        var source = new FakeBrowserSessionSource();

        var error = await FailureAsync(
            new BrowserSessionImporter(source), Store with { BrowserId = browserId }, provider);

        Assert.Equal(BrowserSessionError.BrowserUnavailable, error);
        Assert.Equal(0, source.ReadCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ABackgroundReadForbidsInteraction(bool allowInteraction)
    {
        var source = new FakeBrowserSessionSource
        {
            OnRead = (_, _, allowed) =>
            {
                Assert.Equal(allowInteraction, allowed);
                return [Cookie("SID")];
            },
        };

        await new BrowserSessionImporter(source).ReadCookieHeaderAsync(
            Store, BrowserSessionProvider.Gemini, hasConsent: true, allowInteraction);

        Assert.Equal(1, source.ReadCount);
    }

    [Fact]
    public async Task ADeniedReadKeepsItsReasonAndTriesNoOtherProfile()
    {
        var source = new FakeBrowserSessionSource
        {
            OnRead = (_, _, _) => throw new BrowserSessionException(BrowserSessionError.AccessDenied),
        };

        var error = await FailureAsync(
            new BrowserSessionImporter(source), Store, BrowserSessionProvider.Claude);

        Assert.Equal(BrowserSessionError.AccessDenied, error);
        Assert.Equal(1, source.ReadCount);
    }

    [Fact]
    public async Task AnUnknownFailureShowsNoPrivateDetail()
    {
        var source = new FakeBrowserSessionSource
        {
            OnRead = (_, _, _) => throw new IOException("sensitive-private-detail"),
        };

        var exception = await Assert.ThrowsAsync<BrowserSessionException>(() =>
            new BrowserSessionImporter(source).ReadCookieHeaderAsync(
                Store, BrowserSessionProvider.Claude, hasConsent: true, allowInteraction: true));

        Assert.Equal(BrowserSessionError.Unreadable, exception.Error);
        Assert.DoesNotContain("sensitive-private-detail", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancellationIsNotReportedAsAnUnreadableStore()
    {
        using var cancellation = new CancellationTokenSource();
        var source = new FakeBrowserSessionSource
        {
            OnRead = (_, _, _) =>
            {
                cancellation.Cancel();
                return [Cookie("SID")];
            },
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new BrowserSessionImporter(source).ReadCookieHeaderAsync(
                Store, BrowserSessionProvider.Gemini, hasConsent: true, allowInteraction: true, cancellation.Token));
    }

    [Fact]
    public void EachCallGoesOnlyToTheSourceThatOwnsTheBrowser()
    {
        var firefox = new FakeBrowserSessionSource { OnDiscover = _ => [Store] };
        var app = new FakeBrowserSessionSource();
        var composite = Composite(firefox, app);

        Assert.Equal([Store], composite.Discover("firefox"));
        Assert.Empty(composite.Discover("chrome"));

        composite.OpenLogin(Store with { BrowserId = "claudeusage" }, BrowserSessionProvider.Gemini, 3);
        composite.OpenLogin(null, BrowserSessionProvider.Claude, 0);

        Assert.Equal(3, Assert.Single(app.Logins).AccountIndex);
        Assert.Null(Assert.Single(firefox.Logins).Store);
    }

    [Fact]
    public async Task AnUnknownBrowserHasNoSourceToReadFrom()
    {
        var composite = Composite(new FakeBrowserSessionSource(), new FakeBrowserSessionSource());

        var exception = await Assert.ThrowsAsync<BrowserSessionException>(() =>
            composite.ReadAsync(Store with { BrowserId = "edge" }, BrowserSessionProvider.Gemini, true));

        Assert.Equal(BrowserSessionError.BrowserUnavailable, exception.Error);
    }

    private static CompositeBrowserSessionSource Composite(
        IBrowserSessionSource firefox,
        IBrowserSessionSource app) =>
        new(new Dictionary<string, IBrowserSessionSource>
        {
            [BrowserNames.Firefox] = firefox,
            [BrowserNames.App] = app,
        }, BrowserNames.Firefox);

    private static async Task<BrowserSessionError> FailureAsync(
        BrowserSessionImporter importer,
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool hasConsent = true) =>
        (await Assert.ThrowsAsync<BrowserSessionException>(() =>
            importer.ReadCookieHeaderAsync(store, provider, hasConsent, allowInteraction: true))).Error;
}
