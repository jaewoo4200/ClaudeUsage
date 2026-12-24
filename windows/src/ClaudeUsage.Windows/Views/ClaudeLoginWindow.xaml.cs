using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Views;

public sealed class ClaudeLoginCompletedEventArgs(DateTimeOffset completedAt) : EventArgs
{
    public DateTimeOffset CompletedAt { get; } = completedAt;
}

/// <summary>
/// Signs in to claude.ai in a browser that forgets everything when the window closes, and saves
/// only the session and the organization last used. A session from another browser can be
/// connected instead through the sheet above the window.
/// </summary>
public partial class ClaudeLoginWindow : Window
{
    private const string ClaudeHost = "claude.ai";
    private const string FailureMark = "⚠️ ";
    private static readonly TimeSpan CaptureInterval = TimeSpan.FromMilliseconds(1_500);

    private readonly IClaudeCookieStore _cookieStore;
    private readonly AppSettings _settings;
    private readonly ClaudeSessionImport _import;
    private readonly Func<string, Task<CoreWebView2Environment>> _createEnvironment;
    private readonly ClaudeLoginCapture _capture;
    private readonly ClaudeLoginPopups _popups;
    private readonly DispatcherTimer _captureTimer;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly string _profilePath = Path.Combine(
        ClaudeLoginProfileCleanup.ProfileRoot,
        $"login-{Guid.NewGuid():N}");

    private FileStream? _profileLease;
    private CoreWebView2Environment? _environment;
    private WebViewGuard? _guard;
    private BrowserConnectionWindow? _sheet;
    private Func<string> _status;
    private Task? _initialization;
    private Task? _cleanup;
    private bool _isInitialized;
    private bool _isClosing;
    private bool _allowClose;

    /// <param name="cookieStore">Receives the session.</param>
    /// <param name="settings">Supplies the language, and the theme of the sheet.</param>
    /// <param name="import">Connects a session from another browser.</param>
    public ClaudeLoginWindow(IClaudeCookieStore cookieStore, AppSettings settings, ClaudeSessionImport import)
        : this(cookieStore, settings, import, WebViewEnvironment.CreateAsync)
    {
    }

    internal ClaudeLoginWindow(
        IClaudeCookieStore cookieStore,
        AppSettings settings,
        ClaudeSessionImport import,
        Func<string, Task<CoreWebView2Environment>> createEnvironment)
    {
        _cookieStore = cookieStore ?? throw new ArgumentNullException(nameof(cookieStore));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _import = import ?? throw new ArgumentNullException(nameof(import));
        _createEnvironment = createEnvironment ?? throw new ArgumentNullException(nameof(createEnvironment));
        _capture = new ClaudeLoginCapture(cookieStore);
        _popups = new ClaudeLoginPopups(this, OnPageShown, OnBlocked);
        _status = () => T("login_email_hint");
        InitializeComponent();
        WindowCaption.FollowAppTheme(this);
        ShowTexts();

        _captureTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = CaptureInterval };
        _captureTimer.Tick += (_, _) => _ = TryCaptureAsync();
        PropertyChangedEventManager.AddHandler(_settings, OnLanguageChanged, nameof(AppSettings.Language));
        Loaded += OnLoaded;
    }

    /// <summary>Raised once, after a session was saved.</summary>
    public event EventHandler<ClaudeLoginCompletedEventArgs>? LoginCompleted;

    public bool LoginSucceeded => _capture.IsCompleted;

    internal BrowserConnectionWindow? Sheet => _sheet;

    internal ClaudeLoginPopups Popups => _popups;

    /// <summary>Signs out: removes the saved session and what this window's browser stored.</summary>
    public async Task DisconnectAndCloseAsync()
    {
        StopCapture();
        await _capture.DrainAsync();
        try
        {
            await _cookieStore.ClearAsync(CancellationToken.None);
            if (LoginWebView.CoreWebView2 is { } core)
            {
                await ClearBrowserAsync(core);
            }
        }
        finally
        {
            _allowClose = true;
            Close();
        }
    }

    public void CancelLoginAndClose()
    {
        StopCapture();
        _allowClose = true;
        Close();
    }

    public async Task CancelLoginAndCloseAsync()
    {
        StopCapture();
        await _capture.DrainAsync();
        _lifetime.Cancel();
        if (_initialization is not null)
        {
            await _initialization;
        }

        await CleanUpAsync();
        _allowClose = true;
        if (IsVisible)
        {
            Close();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        StopCapture();
        CloseSheet();
        if (!_allowClose && _isInitialized)
        {
            e.Cancel = true;
            if (_cleanup is null)
            {
                _ = CloseAfterCleanupAsync();
            }
        }

        base.OnClosing(e);
    }

    protected override async void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        PropertyChangedEventManager.RemoveHandler(
            _settings, OnLanguageChanged, nameof(AppSettings.Language));
        _lifetime.Cancel();
        if (_initialization is not null)
        {
            await _initialization;
        }

        await CleanUpAsync();
        _capture.Dispose();
        _lifetime.Dispose();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        _initialization = InitializeBrowserAsync();
        await _initialization;
    }

    private async Task InitializeBrowserAsync()
    {
        SetStatus(() => T("loading_status"));
        try
        {
            await ClaudeLoginProfileCleanup.CleanupStaleProfilesAsync(_lifetime.Token);
            _profileLease = ClaudeLoginProfileCleanup.AcquireProfileLease(_profilePath);
            _environment = await _createEnvironment(_profilePath);
            _lifetime.Token.ThrowIfCancellationRequested();
            await LoginWebView.StartInPrivateAsync(_environment);
            _lifetime.Token.ThrowIfCancellationRequested();

            var core = LoginWebView.CoreWebView2;
            _guard = new WebViewGuard(core, ClaudeLoginSecurityPolicy.IsAllowedNavigation, OnBlocked);
            core.NewWindowRequested += Core_NewWindowRequested;
            core.NavigationCompleted += Core_NavigationCompleted;
            _isInitialized = true;
            if (_sheet is null)
            {
                _capture.Resume();
            }

            _captureTimer.Start();
            LoadSignInPage(core);
        }
        catch (OperationCanceledException)
        {
            // The window was closed while WebView2 was starting.
        }
        catch (WebView2RuntimeNotFoundException)
        {
            SetStatus(() => FailureMark + T("login_runtime_missing"));
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            SetStatus(() => FailureMark + T("login_start_failed"));
        }
    }

    private void LoadSignInPage(CoreWebView2 core)
    {
        SetStatus(() => T("loading_status"));
        core.Navigate(BrowserSessionScope.LoginUri(BrowserSessionProvider.Claude, accountIndex: 0).AbsoluteUri);
    }

    private void Core_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        switch (WebViewEnvironment.OutcomeOf(e))
        {
            case WebViewPageOutcome.Shown:
                OnPageShown(LoginWebView.CoreWebView2?.Source);
                break;
            case WebViewPageOutcome.Failed:
                SetStatus(() => FailureMark + T("login_page_failed"));
                break;
            default:
                break;
        }
    }

    private void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (_environment is null || _isClosing || _capture.IsCompleted || _sheet is not null)
        {
            e.Handled = true;
            return;
        }

        _popups.Open(_environment, e);
    }

    /// <summary>Runs after each page of the window or of a popup.</summary>
    private void OnPageShown(string? address)
    {
        if (Uri.TryCreate(address, UriKind.Absolute, out var page) && page.Host.Length > 0)
        {
            SetStatus(page.Host == ClaudeHost ? () => T("login_email_hint") : () => page.Host);
        }

        _ = TryCaptureAsync();
    }

    private void OnBlocked(WebViewBlock block, string? address) => SetStatus(() =>
        T(block == WebViewBlock.Download ? "login_download_blocked" : "login_page_blocked"));

    private async Task TryCaptureAsync()
    {
        if (_isClosing || !_isInitialized || LoginWebView.CoreWebView2 is not { } core)
        {
            return;
        }

        try
        {
            switch (await _capture.TryTakeAsync(core.Source, () => ReadCookiesAsync(core), _lifetime.Token))
            {
                case ClaudeLoginCaptureResult.Saved:
                    await CompleteAsync();
                    break;
                case ClaudeLoginCaptureResult.SaveFailed:
                    SetStatus(() => FailureMark + T("login_keychain_error"));
                    break;
                default:
                    break;
            }
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or ObjectDisposedException or COMException)
        {
            // The window is closing.
        }
    }

    private static async Task<IReadOnlyList<ClaudeLoginCookieCandidate>> ReadCookiesAsync(CoreWebView2 core)
    {
        var cookies = await core.CookieManager.GetCookiesAsync($"https://{ClaudeHost}");
        return [.. cookies.Select(cookie =>
            new ClaudeLoginCookieCandidate(cookie.Name, cookie.Value, cookie.Domain, cookie.Path))];
    }

    private async Task CompleteAsync()
    {
        _captureTimer.Stop();
        LoginCompleted?.Invoke(this, new ClaudeLoginCompletedEventArgs(DateTimeOffset.Now));
        await CloseAfterCleanupAsync();
    }

    private void ReloadButton_Click(object sender, RoutedEventArgs e)
    {
        if (LoginWebView.CoreWebView2 is not { } core)
        {
            return;
        }

        SetStatus(() => T("loading_status"));
        try
        {
            core.Reload();
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // The browser process ended, and only a new window starts another one.
            SetStatus(() => FailureMark + T("login_start_failed"));
        }
    }

    /// <summary>Starts over with an empty browser. The session the app already saved stays.</summary>
    private async void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (LoginWebView.CoreWebView2 is not { } core || _isClosing)
        {
            return;
        }

        _popups.CloseAll();
        _capture.Pause();
        try
        {
            await _capture.DrainAsync();
            await ClearBrowserAsync(core);
            if (!_isClosing)
            {
                LoadSignInPage(core);
                _capture.Resume();
            }
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // Taking a session stays paused, because the old one may still be there.
            SetStatus(() => FailureMark + T("login_clear_failed"));
        }
    }

    private void BrowserConnectionButton_Click(object sender, RoutedEventArgs e) => OpenSheet();

    private void OpenSheet()
    {
        SetStatus(() => T("login_browser_hint"));
        if (_sheet is not null || _isClosing || _capture.IsCompleted)
        {
            return;
        }

        _capture.Pause();
        _popups.CloseAll();
        var model = new BrowserConnectionModel(
            BrowserSessionProvider.Claude, _import.Source, _import.Importer, AcceptAsync);
        var form = new BrowserConnectionForm(
            model, _settings, new BrowserConnectionFormActions(Cancel: CloseSheet));
        _sheet = new BrowserConnectionWindow(form, _settings, "login_browser_session")
        {
            Owner = this,
            ShowActivated = IsActive,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        _sheet.Closing += (_, _) => SetInputEnabled(true);
        _sheet.Closed += OnSheetClosed;
        SetInputEnabled(false);
        _sheet.Show();
    }

    private void CloseSheet() => _sheet?.Close();

    private void OnSheetClosed(object? sender, EventArgs e)
    {
        _sheet = null;
        if (_isInitialized && !_isClosing)
        {
            _capture.Resume();
        }
    }

    /// <summary>Checks a session from the sheet with one request, then saves it and closes both windows.</summary>
    private async Task AcceptAsync(
        string cookieHeader,
        int accountIndex,
        GeminiRecoverySource? recoverySource,
        CancellationToken cancellationToken)
    {
        await _import.ValidateAsync(cookieHeader, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!await _capture.SaveAsync(cookieHeader, cancellationToken))
        {
            throw new BrowserConnectionException("login_keychain_error");
        }

        _ = Dispatcher.BeginInvoke(() => _ = CompleteAsync());
    }

    /// <summary>The sheet blocks only this window, so the rest of the app stays usable.</summary>
    private void SetInputEnabled(bool isEnabled)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != nint.Zero)
        {
            EnableWindow(handle, isEnabled);
        }
    }

    private void SetStatus(Func<string> status)
    {
        _status = status;
        WholeWordText.SetText(StatusText, status());
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => ShowTexts();

    private void ShowTexts()
    {
        ReloadButton.Content = $"↻ {T("login_reload")}";
        WholeWordText.SetText(StatusText, _status());
    }

    private string T(string key) => L10n.T(key, _settings.Language);

    private void StopCapture()
    {
        _isClosing = true;
        _capture.Pause();
        _captureTimer.Stop();
    }

    private async Task CloseAfterCleanupAsync()
    {
        StopCapture();
        CloseSheet();
        await _capture.DrainAsync();
        await CleanUpAsync();
        if (!IsVisible)
        {
            return;
        }

        _allowClose = true;
        Close();
    }

    private Task CleanUpAsync() => _cleanup ??= CleanUpCoreAsync();

    private async Task CleanUpCoreAsync()
    {
        _captureTimer.Stop();
        _popups.CloseAll();
        if (LoginWebView.CoreWebView2 is { } core)
        {
            _guard?.Dispose();
            try
            {
                core.NewWindowRequested -= Core_NewWindowRequested;
                core.NavigationCompleted -= Core_NavigationCompleted;
                core.Stop();
                await ClearBrowserAsync(core);
            }
            catch (Exception exception) when (WebViewFailure.IsExpected(exception))
            {
                // The temporary profile is also removed below.
            }
        }

        try
        {
            LoginWebView.Dispose();
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // Releasing the profile lease still lets the next start clean up.
        }
        finally
        {
            _profileLease?.Dispose();
            _profileLease = null;
        }

        await ClaudeLoginProfileCleanup.DeleteProfileWithRetryAsync(_profilePath);
    }

    private static async Task ClearBrowserAsync(CoreWebView2 core)
    {
        core.CookieManager.DeleteAllCookies();
        await core.Profile.ClearBrowsingDataAsync();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(nint window, [MarshalAs(UnmanagedType.Bool)] bool isEnabled);
}
