using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;
using Microsoft.Web.WebView2.Core;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

public sealed class GeminiConnectionPresenterTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly FakeConnectionSource _source = new();
    private readonly FakeGeminiSignIn _signIn = new();
    private readonly FakeGeminiConnection _connection = new();
    private readonly AppSettings _settings = new() { Language = AppLanguage.English };
    private readonly GeminiWebViewProfile _profile;
    private readonly List<string> _warnings = [];

    public GeminiConnectionPresenterTests()
    {
        _profile = CreateProfile("gemini");
        _source.OnDiscover = browser => browser == BrowserNames.App ? [AppStore] : [FirefoxStore];
        _source.ReturnCookies(Cookie("SID"));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AnApprovedAppSignInIsKeptForAutomaticReconnection() => ConnectUiThread.Run(async () =>
    {
        var presenter = Presenter();
        var window = presenter.Create();

        await ConnectAsync(window, AppStore, isAutomatic: true);

        var (header, account, source) = Assert.Single(_connection.Connected);
        Assert.Equal(("SID=fixture", 0), (header, account));
        Assert.True(source!.Matches(AppStore, 0));
        Assert.Equal("browser_connected", window.Form.Model.Message?.Key);
        Assert.Equal(source, window.Form.Recovery.Source);
        Assert.Equal(1, _signIn.CloseCount);
        await CloseAsync(presenter, window);
        Assert.True(_profile.Exists);
    });

    [Theory]
    [InlineData(BrowserNames.App, false)]
    [InlineData(BrowserNames.Firefox, true)]
    public void ASignInThatNoReconnectionUsesIsRemovedAfterConnecting(
        string browser,
        bool isAutomatic) => ConnectUiThread.Run(async () =>
    {
        Assert.True(_profile.Keep());
        var presenter = Presenter();

        await ConnectAsync(
            presenter.Create(), browser == BrowserNames.App ? AppStore : FirefoxStore, isAutomatic);
        await presenter.CleanUp;

        Assert.False(_profile.Exists);
    });

    [Fact]
    public void ClosingWithoutConnectingRemovesTheSignIn() => ConnectUiThread.Run(async () =>
    {
        var presenter = Presenter();
        var window = presenter.Create();

        await CloseAsync(presenter, window);

        Assert.False(_profile.Exists);
        Assert.Equal(1, _signIn.CloseCount);
        Assert.Null(presenter.Window);
        Assert.NotSame(window, presenter.Create());
    });

    [Fact]
    public void ClosingWhileConnectingWaitsForTheAnswerBeforeItDecides() => ConnectUiThread.Run(async () =>
    {
        var answer = new TaskCompletionSource();
        _connection.OnConnect = _ => answer.Task;
        var presenter = Presenter();
        var window = presenter.Create();
        var connecting = ConnectAsync(window, AppStore, isAutomatic: true);
        await ConnectUiThread.SettleAsync();

        window.Close();
        Assert.False(presenter.CleanUp.IsCompleted);
        answer.SetResult();
        await connecting;
        await presenter.CleanUp;

        Assert.True(_profile.Exists);
    });

    [Fact]
    public void ARejectedSessionStaysInTheFormAndTheSignInSurvivesForAnotherTry() => ConnectUiThread.Run(async () =>
    {
        _connection.OnConnect = _ => Task.FromException(new GeminiUsageException(GeminiUsageError.RequestRejected));
        var presenter = Presenter();
        var window = presenter.Create();

        await ConnectAsync(window, AppStore, isAutomatic: true);

        Assert.Equal("gemini_request_rejected", window.Form.Model.Message?.Key);
        Assert.True(_profile.Exists);
        Assert.Equal(0, _signIn.CloseCount);
    });

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "gemini_keychain_remove_error")]
    public void DisconnectingCancelsTheFormAndSignsTheAppsBrowserOut(
        bool canRemove,
        string? expectedKey) => ConnectUiThread.Run(async () =>
    {
        Assert.True(_profile.Keep());
        _connection.CanRemoveSession = canRemove;
        var presenter = Presenter();
        var window = presenter.Create();
        ConnectRendering.Host(Detach(window), _settings);
        window.Form.Model.Consent = true;

        Click(window.Form, "gemini-disconnect");
        await presenter.CleanUp;

        Assert.Equal(["disconnect"], _connection.Calls);
        Assert.Equal(expectedKey, window.Form.Model.Message?.Key);
        Assert.False(window.Form.Model.Consent);
        Assert.False(_profile.Exists);
    });

    [Fact]
    public void StoppingReconnectionRemovesItsRowAndTheSignIn() => ConnectUiThread.Run(async () =>
    {
        Assert.True(_profile.Keep());
        _connection.RecoverySource = GeminiRecoverySource.Create(AppStore, 3, hasConsent: true, Now);
        var presenter = Presenter();
        var window = presenter.Create();
        ConnectRendering.Host(Detach(window), _settings);
        Assert.Equal(3, window.Form.Model.AccountIndex);
        Assert.True(window.Form.Model.AutomaticRecoveryConsent);

        Click(window.Form, "gemini-disable-recovery");
        await presenter.CleanUp;

        Assert.Equal(["disable"], _connection.Calls);
        Assert.Equal("gemini_reconnect_disabled", window.Form.Model.Message?.Key);
        Assert.Null(window.Form.Recovery.Source);
        Assert.False(_profile.Exists);
    });

    [Fact]
    public void TheFormSaysWhenTheGoogleSignInCouldNotBeDeleted() => ConnectUiThread.Run(async () =>
    {
        // Giving up takes some seconds, so both buttons are tried at once.
        var messages = await Task.WhenAll(
            MessageOfOpenFormAsync("gemini-disconnect"),
            MessageOfOpenFormAsync("gemini-disable-recovery"));

        string?[] expected = ["gemini_disconnected_data_left", "gemini_reconnect_disabled_data_left"];
        Assert.Equal(expected, messages);
        Assert.Empty(_warnings);
    });

    [Fact]
    public void AfterTheFormClosedAWarningSaysItUnlessTheAppEnds() => ConnectUiThread.Run(async () =>
    {
        await Task.WhenAll(DisconnectAndCloseAsync(appEnds: false), DisconnectAndCloseAsync(appEnds: true));

        Assert.Equal(["gemini_disconnected_data_left"], _warnings);
    });

    [Fact]
    public void SummariesFollowTheConnectionUntilTheWindowCloses() => ConnectUiThread.Run(() =>
    {
        var presenter = Presenter();
        var window = presenter.Create();

        _connection.RecoveryAttemptSummary = "Attempt fixture";
        _connection.RefreshFailureSummary = "Failure fixture";
        _connection.NotifyChanged();
        Assert.Equal(new BrowserConnectionRecovery(null, "Attempt fixture", "Failure fixture"), window.Form.Recovery);

        window.Close();
        _connection.RecoveryAttemptSummary = "Later";
        _connection.NotifyChanged();
        Assert.Equal("Attempt fixture", window.Form.Recovery.AttemptSummary);
    });

    private GeminiConnectionPresenter Presenter() => Presenter(_profile, _connection);

    private GeminiConnectionPresenter Presenter(GeminiWebViewProfile profile, FakeGeminiConnection connection) => new(
        _source,
        new BrowserSessionImporter(_source),
        _signIn,
        profile,
        connection,
        _settings,
        message => _warnings.Add(message.Key));

    private GeminiWebViewProfile CreateProfile(string name)
    {
        var profile = new GeminiWebViewProfile(
            _folder.PathOf(name),
            _ => Task.FromException<CoreWebView2Environment>(
                new InvalidOperationException("No browser starts in this test.")));
        Directory.CreateDirectory(profile.Folder);
        return profile;
    }

    /// <summary>Holds a file of the profile open, as a browser process does that has not ended yet.</summary>
    private static FileStream Lock(GeminiWebViewProfile profile) =>
        new(Path.Combine(profile.Folder, "Cookies"), FileMode.Create, FileAccess.Write, FileShare.None);

    private async Task<string?> MessageOfOpenFormAsync(string button)
    {
        var profile = CreateProfile(button);
        var presenter = Presenter(profile, new FakeGeminiConnection
        {
            RecoverySource = GeminiRecoverySource.Create(AppStore, 0, hasConsent: true, Now),
        });
        var window = presenter.Create();
        ConnectRendering.Host(Detach(window), _settings);
        using (Lock(profile))
        {
            Click(window.Form, button);
            await presenter.CleanUp;
        }

        Assert.True(profile.Exists);
        return window.Form.Model.Message?.Key;
    }

    private async Task DisconnectAndCloseAsync(bool appEnds)
    {
        var profile = CreateProfile(appEnds ? "ending" : "closed");
        var presenter = Presenter(profile, new FakeGeminiConnection());
        var window = presenter.Create();
        ConnectRendering.Host(Detach(window), _settings);
        Task closing;
        using (Lock(profile))
        {
            Click(window.Form, "gemini-disconnect");
            var deleting = presenter.CleanUp;
            closing = appEnds ? presenter.CloseAsync() : CloseAsync(presenter, window);
            await deleting;
        }

        await closing;
        Assert.False(profile.Exists);
    }

    private static async Task ConnectAsync(
        BrowserConnectionWindow window,
        BrowserSessionStore store,
        bool isAutomatic)
    {
        var model = window.Form.Model;
        model.Browser = store.BrowserId;
        await model.ReloadProfilesAsync();
        Assert.Equal(store, model.SelectedStore);
        model.Consent = true;
        model.AutomaticRecoveryConsent = isAutomatic;
        await model.ConnectAsync();
    }

    private static async Task CloseAsync(GeminiConnectionPresenter presenter, BrowserConnectionWindow window)
    {
        window.Close();
        await presenter.CleanUp;
    }

    /// <summary>A window that is not shown lays nothing out, so the form is measured on its own.</summary>
    private static BrowserConnectionForm Detach(BrowserConnectionWindow window)
    {
        window.Content = null;
        return window.Form;
    }

    private static void Click(DependencyObject root, string automationId) =>
        ConnectRendering.ById<Button>(root, automationId).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
}
