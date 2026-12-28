using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// Shows Google's own sign-in page in the app's Gemini profile. The window never fills in or
/// presses anything, and it never connects: the user does that in the connection form.
/// </summary>
internal partial class GeminiSignInWindow : Window
{
    private const string FailureMark = "⚠️ ";
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(1_500);
    private static readonly TimeSpan ConfirmationTime = TimeSpan.FromMilliseconds(1_500);

    private readonly GeminiWebViewProfile _profile;
    private readonly AppSettings _settings;
    private readonly TimeProvider _time;
    private readonly DispatcherTimer _checkTimer;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly TaskCompletionSource _released = new();

    private Uri _page;
    private Func<string> _status;
    private Task? _start;
    private IDisposable? _lease;
    private WebViewGuard? _guard;
    private GeminiSignInTracker? _tracker;
    private bool _isFinished;

    internal GeminiSignInWindow(
        GeminiWebViewProfile profile,
        AppSettings settings,
        Uri page,
        TimeProvider? time = null)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _page = page ?? throw new ArgumentNullException(nameof(page));
        _time = time ?? TimeProvider.System;
        _status = () => T("loading_status");
        InitializeComponent();
        WindowCaption.FollowAppTheme(this);
        ShowTexts();
        _checkTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = CheckInterval };
        _checkTimer.Tick += (_, _) => _ = CheckSignInAsync();
        PropertyChangedEventManager.AddHandler(settings, OnLanguageChanged, nameof(AppSettings.Language));
        Loaded += OnLoaded;
    }

    /// <summary>Raised once, after a new sign-in, just before the window closes itself.</summary>
    internal event EventHandler? SignedIn;

    /// <summary>Completes when the browser ended and the profile is free again.</summary>
    internal Task Released => _released.Task;

    private CoreWebView2? Core => _tracker is null ? null : LoginWebView.CoreWebView2;

    /// <summary>Shows another page, for example for a different account number.</summary>
    internal void Navigate(Uri page)
    {
        _page = page ?? throw new ArgumentNullException(nameof(page));
        if (Core is { } core && !_isFinished)
        {
            Load(core);
        }
    }

    /// <summary>Reads the cookies now. Null when the browser did not start.</summary>
    internal async Task<IReadOnlyList<BrowserCookieRecord>?> ReadCookiesAsync()
    {
        if (_start is not null)
        {
            await _start;
        }

        try
        {
            return Core is { } core
                ? await WebViewCookies.ReadAsync(core, BrowserSessionProvider.Gemini)
                : null;
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            throw new BrowserSessionException(BrowserSessionError.Unreadable, exception);
        }
    }

    protected override async void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _isFinished = true;
        _checkTimer.Stop();
        PropertyChangedEventManager.RemoveHandler(_settings, OnLanguageChanged, nameof(AppSettings.Language));
        _lifetime.Cancel();
        if (_start is not null)
        {
            await _start;
        }

        Release();
        _lifetime.Dispose();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        _start = StartAsync();
        await _start;
    }

    private async Task StartAsync()
    {
        try
        {
            _lease = await _profile.AcquireAsync(_lifetime.Token);
            var environment = await _profile.OpenAsync();
            _lifetime.Token.ThrowIfCancellationRequested();
            await LoginWebView.EnsureCoreWebView2Async(environment);
            _lifetime.Token.ThrowIfCancellationRequested();

            var core = LoginWebView.CoreWebView2;
            _guard = new WebViewGuard(core, GeminiNavigationPolicy.IsAllowedForSignIn, OnBlocked);
            core.NewWindowRequested += Core_NewWindowRequested;
            core.NavigationCompleted += Core_NavigationCompleted;
            _tracker = new GeminiSignInTracker(
                await WebViewCookies.ReadAsync(core, BrowserSessionProvider.Gemini), _time);
            _lifetime.Token.ThrowIfCancellationRequested();
            _checkTimer.Start();
            Load(core);
        }
        catch (OperationCanceledException)
        {
            // The window was closed while its browser started.
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            var key = exception is WebView2RuntimeNotFoundException ? "login_runtime_missing" : "login_start_failed";
            SetStatus(() => FailureMark + T(key));
            Release();
        }
    }

    private void Load(CoreWebView2 core)
    {
        SetStatus(() => T("loading_status"));
        core.Navigate(_page.AbsoluteUri);
    }

    /// <summary>A page that asks for its own window is shown here, so there is only one to close.</summary>
    private void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (GeminiNavigationPolicy.IsAllowedForSignIn(e.Uri))
        {
            LoginWebView.CoreWebView2?.Navigate(e.Uri);
        }
        else
        {
            OnBlocked(WebViewBlock.Page, e.Uri);
        }
    }

    private void Core_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_isFinished || Core is not { } core)
        {
            return;
        }

        switch (WebViewEnvironment.OutcomeOf(e))
        {
            case WebViewPageOutcome.Shown:
                ShowPageStatus(core.Source);
                _ = CheckSignInAsync();
                break;
            case WebViewPageOutcome.Failed:
                SetStatus(() => FailureMark + T("login_page_failed"));
                break;
            default:
                break;
        }
    }

    private void ShowPageStatus(string address)
    {
        if (GeminiNavigationPolicy.IsRefusal(address))
        {
            SetStatus(() => FailureMark + T("gemini_login_refused"));
        }
        else if (Uri.TryCreate(address, UriKind.Absolute, out var page) && page.Host.Length > 0)
        {
            SetStatus(() => page.Host);
        }
    }

    private void OnBlocked(WebViewBlock block, string? address) => SetStatus(() =>
        T(block == WebViewBlock.Download ? "login_download_blocked" : "login_page_blocked"));

    private async Task CheckSignInAsync()
    {
        if (_isFinished
            || _tracker is not { } tracker
            || Core is not { } core
            || !GeminiNavigationPolicy.IsGeminiPage(core.Source))
        {
            return;
        }

        try
        {
            var state = tracker.Observe(await WebViewCookies.ReadAsync(core, BrowserSessionProvider.Gemini));
            if (_isFinished || state == GeminiSignInState.SignedOut)
            {
                return;
            }

            SetStatus(() => T("gemini_login_confirmed"));
            if (state == GeminiSignInState.JustSignedIn)
            {
                await FinishAsync();
            }
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // The browser is closing. Connecting later reports a session that cannot be read.
        }
    }

    private async Task FinishAsync()
    {
        _isFinished = true;
        _checkTimer.Stop();
        try
        {
            await Task.Delay(ConfirmationTime, _lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        SignedIn?.Invoke(this, EventArgs.Empty);
        Close();
    }

    private void OnReload(object sender, RoutedEventArgs e)
    {
        if (Core is not { } core || _isFinished)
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

    private void Release()
    {
        _tracker = null;
        _checkTimer.Stop();
        try
        {
            _guard?.Dispose();
            LoginWebView.Dispose();
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // A browser that already ended needs no closing.
        }
        finally
        {
            _lease?.Dispose();
            _released.TrySetResult();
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
}
