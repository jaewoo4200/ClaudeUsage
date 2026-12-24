using System.Net.Http;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Views;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;

namespace ClaudeUsage.Windows.Tests;

public sealed class BrowserConnectionModelTests
{
    private readonly FakeConnectionSource _source = new();
    private readonly List<(string Header, int AccountIndex, GeminiRecoverySource? Source)> _accepted = [];

    public BrowserConnectionModelTests() =>
        _source.OnDiscover = browser => browser == BrowserNames.Firefox ? [FirefoxStore] : [AppStore];

    [Theory]
    [InlineData(BrowserSessionProvider.Gemini, false, false, false)]
    [InlineData(BrowserSessionProvider.Gemini, false, true, true)]
    [InlineData(BrowserSessionProvider.Gemini, true, true, false)]
    [InlineData(BrowserSessionProvider.Claude, false, true, false)]
    public async Task AutomaticRecoveryNeedsItsOwnConsentAndNeverAppliesToManualOrClaude(
        BrowserSessionProvider provider,
        bool isManual,
        bool isAutomatic,
        bool expectsSource)
    {
        _source.ReturnCookies(Cookie("SID"), Cookie("sessionKey", ClaudeSession, "claude.ai"));
        var model = Model(provider);
        Assert.False(model.AutomaticRecoveryConsent);
        model.SelectedStore = FirefoxStore;
        model.AccountIndex = 2;
        model.Manual = isManual;
        model.Secret = "SID=fixture";
        model.Consent = true;
        model.AutomaticRecoveryConsent = isAutomatic;

        await model.ConnectAsync();

        var (_, account, source) = Assert.Single(_accepted);
        Assert.Equal(2, account);
        Assert.Equal(expectsSource, source is not null);
        if (source is not null)
        {
            Assert.True(source.Matches(FirefoxStore, 2));
            Assert.Equal(Now, source.ApprovedAt);
        }

        model.Cancel();
        Assert.False(model.AutomaticRecoveryConsent);
    }

    [Fact]
    public async Task ListingProfilesReadsNoSessionAndGrantsNoConsent()
    {
        var model = Model(BrowserSessionProvider.Claude);

        await model.ReloadProfilesAsync();

        Assert.Equal(FirefoxStore, model.SelectedStore);
        Assert.False(model.Consent);
        Assert.False(model.CanConnect);
        Assert.False(model.Discovering);
        Assert.Empty(_source.Read);
        Assert.Equal([BrowserNames.Firefox], _source.Discovered);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AReopenedFormKeepsAnApprovalOnlyForItsExactProfile(bool isStillThere)
    {
        _source.OnDiscover = _ => isStillThere ? [OtherStore, FirefoxStore] : [OtherStore];
        var model = Model(BrowserSessionProvider.Gemini, Approved());

        await model.ReloadProfilesAsync();

        Assert.Equal(BrowserNames.Firefox, model.Browser);
        Assert.Equal(2, model.AccountIndex);
        Assert.Equal(isStillThere ? FirefoxStore : null, model.SelectedStore);
        Assert.False(model.Consent);
        Assert.Equal(isStillThere, model.AutomaticRecoveryConsent);
        Assert.Empty(_source.Read);
    }

    [Fact]
    public async Task ReconnectingKeepsTheApprovalButAnotherAccountOrManualInputNeedsANewOne()
    {
        _source.ReturnCookies(Cookie("SID"));
        var approved = Approved();
        var model = Model(BrowserSessionProvider.Gemini, approved);
        await model.ReloadProfilesAsync();
        Assert.True(model.AutomaticRecoveryConsent);
        Assert.False(model.Consent);
        model.Consent = true;

        await model.ConnectAsync();

        Assert.Same(approved, Assert.Single(_accepted).Source);
        model.AccountIndex = 1;
        Assert.False(model.AutomaticRecoveryConsent);
        Assert.False(model.Consent);
        model.AccountIndex = 2;
        model.Manual = true;
        Assert.False(model.AutomaticRecoveryConsent);
        model.Manual = false;
        Assert.True(model.AutomaticRecoveryConsent);
        model.Cancel();
        model.AccountIndex = 3;
        model.AccountIndex = 2;
        Assert.False(model.AutomaticRecoveryConsent);
    }

    [Fact]
    public async Task UncheckingAutomaticRecoveryIsRespectedAfterConnecting()
    {
        _source.ReturnCookies(Cookie("SID"));
        var model = Model(BrowserSessionProvider.Gemini, Approved());
        await model.ReloadProfilesAsync();
        model.AutomaticRecoveryConsent = false;
        model.Consent = true;

        await model.ConnectAsync();

        Assert.Null(Assert.Single(_accepted).Source);
        model.AccountIndex = 1;
        model.AccountIndex = 2;
        Assert.False(model.AutomaticRecoveryConsent);
    }

    [Fact]
    public async Task ACancelledReadReachesNeitherValidationNorStorage()
    {
        var read = new TaskCompletionSource<IReadOnlyList<BrowserCookieRecord>>();
        _source.OnRead = (_, _) => read.Task;
        var model = Model(BrowserSessionProvider.Gemini);
        model.SelectedStore = AppStore;
        model.Consent = true;

        var connecting = model.ConnectAsync();
        Assert.True(model.Busy);
        Assert.False(model.CanConnect);
        model.Cancel();
        read.SetResult([Cookie("SID")]);
        await connecting;

        Assert.Empty(_accepted);
        Assert.False(model.Busy);
        Assert.False(model.Consent);
        Assert.Empty(model.Secret);
        Assert.Null(model.Message);
    }

    [Fact]
    public async Task ManualInputNeverReadsABrowserAndKeepsTheAccountNumber()
    {
        var model = Model(BrowserSessionProvider.Gemini);
        model.Manual = true;
        model.Secret = "Cookie: SID=fixture; NID=drop";
        model.AccountIndex = 2;
        model.Consent = true;

        await model.ConnectAsync();

        Assert.Equal(("SID=fixture", 2, null), Assert.Single(_accepted));
        Assert.Empty(_source.Read);
        Assert.Empty(model.Secret);
        Assert.False(model.Busy);
        Assert.Equal("browser_connected", model.Message?.Key);
    }

    [Theory]
    [InlineData(BrowserSessionProvider.Claude, "curl https://claude.ai", "browser_no_session")]
    [InlineData(BrowserSessionProvider.Gemini, "HSID=fixture", "gemini_invalid_cookie")]
    public async Task UnusableManualInputIsRefusedAndForgotten(
        BrowserSessionProvider provider,
        string input,
        string expectedKey)
    {
        var model = Model(provider);
        model.Manual = true;
        model.Secret = input;
        model.Consent = true;

        await model.ConnectAsync();

        Assert.Equal(expectedKey, model.Message?.Key);
        Assert.Empty(_accepted);
        Assert.Empty(model.Secret);
    }

    [Fact]
    public async Task ConnectingNeedsConsentAndAChosenProfileOrAnyManualText()
    {
        var model = Model(BrowserSessionProvider.Claude);
        model.Consent = true;
        Assert.False(model.CanConnect);
        await model.ConnectAsync();
        Assert.Empty(_source.Read);

        model.SelectedStore = FirefoxStore;
        Assert.False(model.CanConnect);
        model.Consent = true;
        Assert.True(model.CanConnect);

        model.Manual = true;
        model.Consent = true;
        Assert.False(model.CanConnect);
        model.Secret = "x";
        Assert.True(model.CanConnect);
        model.Manual = false;
        Assert.Empty(model.Secret);
        Assert.False(model.Consent);
    }

    [Fact]
    public async Task ChangingTheBrowserDropsTheProfileAndListsTheNewOnes()
    {
        var model = Model(BrowserSessionProvider.Gemini, Approved());

        model.Browser = BrowserNames.App;

        Assert.Empty(model.Stores);
        Assert.Null(model.SelectedStore);
        Assert.False(model.AutomaticRecoveryConsent);
        Assert.True(model.Discovering);
        await WaitForDiscoveryAsync(model);
        Assert.Equal(AppStore, model.SelectedStore);
        Assert.False(model.Consent);
    }

    [Fact]
    public async Task OnlyTheNewestProfileListIsShown()
    {
        using var firstMayFinish = new ManualResetEventSlim();
        var calls = 0;
        _source.OnDiscover = _ =>
        {
            if (Interlocked.Increment(ref calls) > 1)
            {
                return [FirefoxStore];
            }

            firstMayFinish.Wait(TimeSpan.FromSeconds(10));
            return [OtherStore];
        };
        var model = Model(BrowserSessionProvider.Claude);

        var first = model.ReloadProfilesAsync();
        await ConnectUiThread.WaitUntilAsync(() => Volatile.Read(ref calls) == 1, "the first list started");
        await model.ReloadProfilesAsync();
        firstMayFinish.Set();
        await first;

        Assert.Equal([FirefoxStore], model.Stores);
        Assert.Equal(FirefoxStore, model.SelectedStore);
    }

    [Fact]
    public async Task AnUnreadableProfileListIsReported()
    {
        _source.OnDiscover = _ => throw new InvalidOperationException("private detail");
        var model = Model(BrowserSessionProvider.Claude);

        await model.ReloadProfilesAsync();

        Assert.Equal("browser_read_failed", model.Message?.Key);
        Assert.False(model.Discovering);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task EveryFailureHasAFixedMessage(Exception failure, string expectedKey)
    {
        _source.ReturnCookies(Cookie("SID"));
        var model = new BrowserConnectionModel(
            BrowserSessionProvider.Gemini,
            _source,
            new BrowserSessionImporter(_source),
            (_, _, _, _) => Task.FromException(failure))
        {
            SelectedStore = AppStore,
            Consent = true,
        };

        await model.ConnectAsync();

        Assert.Equal(expectedKey, model.Message?.Key);
        Assert.Null(model.Message?.Detail);
        Assert.False(model.Busy);
    }

    public static TheoryData<Exception, string> Failures()
    {
        var data = new TheoryData<Exception, string>
        {
            { new BrowserSessionException(BrowserSessionError.ConsentRequired), "browser_consent_required" },
            { new BrowserSessionException(BrowserSessionError.NoSession), "browser_no_session" },
            { new BrowserSessionException(BrowserSessionError.AccessDenied), "browser_access_denied" },
            { new BrowserSessionException(BrowserSessionError.Unreadable), "browser_read_failed" },
            { new BrowserSessionException(BrowserSessionError.Ambiguous), "browser_ambiguous" },
            { new BrowserSessionException(BrowserSessionError.BrowserUnavailable), "browser_unavailable" },
            { new GeminiUsageException(GeminiUsageError.AuthExpired), "gemini_session_expired" },
            { new GeminiUsageException(GeminiUsageError.RequestRejected), "gemini_request_rejected" },
            { new GeminiUsageException(GeminiUsageError.ResponseChanged), "gemini_response_changed" },
            { new GeminiUsageException(GeminiUsageError.NoLimits), "gemini_no_limits" },
            { new GeminiUsageException(GeminiUsageError.RateLimited), "gemini_rate_limited" },
            { new GeminiUsageException(GeminiUsageError.Network), "gemini_network_error" },
            { new GeminiUsageException(GeminiUsageError.Keychain), "login_keychain_error" },
            { new BrowserConnectionException("login_keychain_error"), "login_keychain_error" },
            { new HttpRequestException("private detail"), "login_session_rejected" },
            { new TaskCanceledException("timed out"), "login_session_rejected" },
        };
        return data;
    }

    [Fact]
    public void SigningInOpensTheChosenProfileAndReadsNothing()
    {
        var model = Model(BrowserSessionProvider.Gemini);
        model.SelectedStore = AppStore;
        model.AccountIndex = 3;

        model.OpenLogin();

        Assert.Equal((AppStore, BrowserSessionProvider.Gemini, 3), Assert.Single(_source.Logins));
        Assert.Empty(_source.Read);
        Assert.Null(model.Message);
    }

    [Fact]
    public void SigningInBeforeTheListArrivedStillOpensTheAppsOwnWindow()
    {
        Model(BrowserSessionProvider.Gemini).OpenLogin();
        Model(BrowserSessionProvider.Claude).OpenLogin();

        Assert.Equal(AppStore, _source.Logins[0].Store);
        Assert.Null(_source.Logins[1].Store);
    }

    [Fact]
    public void ABrowserThatDoesNotStartIsReported()
    {
        _source.OnOpenLogin = () => throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        var model = Model(BrowserSessionProvider.Claude);

        model.OpenLogin();

        Assert.Equal("browser_unavailable", model.Message?.Key);
    }

    [Fact]
    public void TheAccountNumberStaysBetweenZeroAndNine()
    {
        var model = Model(BrowserSessionProvider.Gemini);

        model.AccountIndex = 12;
        Assert.Equal(9, model.AccountIndex);
        model.AccountIndex = -1;
        Assert.Equal(0, model.AccountIndex);
    }

    [Fact]
    public void AnApprovalForAnUnknownBrowserIsIgnored()
    {
        var model = Model(BrowserSessionProvider.Gemini, Approved() with { BrowserId = "chrome" });

        Assert.Equal(BrowserNames.App, model.Browser);
        Assert.Null(model.SelectedStore);
        Assert.False(model.AutomaticRecoveryConsent);
    }

    private BrowserConnectionModel Model(
        BrowserSessionProvider provider,
        GeminiRecoverySource? approved = null) =>
        new(
            provider,
            _source,
            new BrowserSessionImporter(_source),
            (header, account, source, _) =>
            {
                _accepted.Add((header, account, source));
                return Task.CompletedTask;
            },
            approved,
            time: new ManualTimeProvider(Now));

    private static Task WaitForDiscoveryAsync(BrowserConnectionModel model) =>
        ConnectUiThread.WaitUntilAsync(() => !model.Discovering, "the profiles were listed");
}
