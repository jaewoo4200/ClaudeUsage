using System.ComponentModel;
using System.Windows;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// Opens the one Gemini connection window and connects its buttons to <see cref="IGeminiConnection"/>.
/// It also decides how long the app's own Google sign-in is kept: only while an approved automatic
/// reconnection uses it. UI thread only.
/// </summary>
public sealed class GeminiConnectionPresenter
{
    private readonly IBrowserSessionSource _source;
    private readonly IBrowserSessionImporter _importer;
    private readonly IGeminiSignIn _signIn;
    private readonly GeminiWebViewProfile _profile;
    private readonly IGeminiConnection _connection;
    private readonly AppSettings _settings;
    private readonly Action<LocalizedMessage> _warn;

    private BrowserConnectionWindow? _window;
    private Task _accepting = Task.CompletedTask;
    private bool _isEnding;

    internal GeminiConnectionPresenter(
        IBrowserSessionSource source,
        IBrowserSessionImporter importer,
        IGeminiSignIn signIn,
        GeminiWebViewProfile profile,
        IGeminiConnection connection,
        AppSettings settings,
        Action<LocalizedMessage>? warn = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
        _signIn = signIn ?? throw new ArgumentNullException(nameof(signIn));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _warn = warn ?? ShowWarning;
        _signIn.SignedIn += (_, _) => Activate();
    }

    internal BrowserConnectionWindow? Window => _window;

    /// <summary>The last removal of the app's own sign-in. Tests and shutdown can await it.</summary>
    internal Task CleanUp { get; private set; } = Task.CompletedTask;

    /// <summary>Opens the window, or brings the open one to the front.</summary>
    public void Show()
    {
        if (_window is not null)
        {
            Activate();
            return;
        }

        var window = Create();
        window.Show();
        window.Activate();
    }

    /// <summary>Closes the connection and the sign-in window, for example when the app ends.</summary>
    public async Task CloseAsync()
    {
        _isEnding = true;
        _window?.Close();
        await CleanUp;
    }

    /// <summary>Creates the window without showing it.</summary>
    internal BrowserConnectionWindow Create()
    {
        var model = new BrowserConnectionModel(
            BrowserSessionProvider.Gemini,
            _source,
            _importer,
            (header, account, recovery, cancellation) =>
                Track(AcceptAsync(header, account, recovery, cancellation)),
            _connection.RecoverySource);
        var form = new BrowserConnectionForm(model, _settings, new BrowserConnectionFormActions(
            Disconnect: () => Disconnect(model),
            DisableRecovery: () => DisableRecovery(model)));
        var window = new BrowserConnectionWindow(form, _settings, "gemini_connect");
        void ShowRecovery(object? sender, EventArgs e) => form.Recovery = CurrentRecovery();

        _connection.Changed += ShowRecovery;
        PropertyChangedEventManager.AddHandler(_settings, ShowRecovery, nameof(AppSettings.Language));
        window.Closed += (_, _) =>
        {
            _connection.Changed -= ShowRecovery;
            PropertyChangedEventManager.RemoveHandler(_settings, ShowRecovery, nameof(AppSettings.Language));
            _window = null;
            CleanUp = CloseSignInAsync();
        };
        form.Recovery = CurrentRecovery();
        _window = window;
        return window;
    }

    private BrowserConnectionRecovery CurrentRecovery() => new(
        _connection.RecoverySource,
        _connection.RecoveryAttemptSummary,
        _connection.RefreshFailureSummary);

    private async Task AcceptAsync(
        string cookieHeader,
        int accountIndex,
        GeminiRecoverySource? recoverySource,
        CancellationToken cancellationToken)
    {
        await _connection.ConnectAsync(cookieHeader, accountIndex, recoverySource, cancellationToken);
        if (recoverySource?.BrowserId == BrowserNames.App && _profile.Keep())
        {
            await _signIn.CloseAsync();
            return;
        }

        ForgetSignIn();
    }

    private void Disconnect(BrowserConnectionModel model)
    {
        if (_connection.Disconnect())
        {
            model.Message = null;
            ForgetSignIn(() => Report(model, new LocalizedMessage("gemini_disconnected_data_left")));
            return;
        }

        // This message asks to disconnect again, which also deletes the sign-in again.
        model.Message = new LocalizedMessage("gemini_keychain_remove_error");
        ForgetSignIn();
    }

    private void DisableRecovery(BrowserConnectionModel model)
    {
        _connection.DisableRecovery();
        model.Message = new LocalizedMessage("gemini_reconnect_disabled");
        ForgetSignIn(() => Report(model, new LocalizedMessage("gemini_reconnect_disabled_data_left")));
    }

    /// <summary>Deleting can outlast the form. Then a message box says what the form cannot.</summary>
    private void Report(BrowserConnectionModel model, LocalizedMessage message)
    {
        if (_window?.Form.Model == model)
        {
            model.Message = message;
        }
        else if (!_isEnding)
        {
            _warn(message);
        }
    }

    private void ShowWarning(LocalizedMessage message) => System.Windows.MessageBox.Show(
        message.Text(_settings.Language),
        L10n.T("gemini_connect", _settings.Language),
        MessageBoxButton.OK,
        MessageBoxImage.Warning);

    private Task Track(Task accepting)
    {
        _accepting = accepting;
        return accepting;
    }

    /// <param name="reportRest">Called when some of its data could not be deleted.</param>
    private void ForgetSignIn(Action? reportRest = null) => CleanUp = ForgetSignInAsync(reportRest);

    private async Task ForgetSignInAsync(Action? reportRest)
    {
        await _signIn.CloseAsync();
        if (!await _profile.DeleteAsync())
        {
            reportRest?.Invoke();
        }
    }

    /// <summary>A sign-in that was never connected, or not approved for reuse, is removed.</summary>
    private async Task CloseSignInAsync()
    {
        try
        {
            // The connection may still finish and approve the sign-in for reuse.
            await _accepting;
        }
        catch (Exception)
        {
            // The form already showed why it failed, or the user cancelled it.
        }

        await _signIn.CloseAsync();
        await _profile.DeleteUnlessKeptAsync();
    }

    private void Activate()
    {
        if (_window is { } window)
        {
            WindowActivationPolicy.RestoreAndActivate(window);
        }
    }
}
