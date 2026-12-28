using ClaudeUsage.Core.Browser;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Services;

/// <summary>A WebView2 without a window. Create, use and dispose it on the UI thread.</summary>
internal sealed class GeminiHiddenPage : IGeminiHiddenPage
{
    /// <summary>HWND_MESSAGE: a parent that is never shown.</summary>
    internal static readonly nint MessageOnlyParent = -3;

    private readonly CoreWebView2Controller _controller;
    private readonly WebViewGuard _guard;
    private readonly IDisposable _lease;
    private string? _blockedAddress;

    private GeminiHiddenPage(CoreWebView2Controller controller, IDisposable lease)
    {
        _controller = controller;
        _lease = lease;
        _controller.IsVisible = false;
        _guard = new WebViewGuard(
            controller.CoreWebView2,
            GeminiNavigationPolicy.IsAllowedForRenewal,
            (_, address) => _blockedAddress ??= address);
        controller.CoreWebView2.NewWindowRequested += Core_NewWindowRequested;
    }

    /// <exception cref="BrowserSessionException">Nobody signed in, or WebView2 cannot start.</exception>
    internal static async Task<IGeminiHiddenPage> OpenAsync(
        GeminiWebViewProfile profile,
        CancellationToken cancellationToken)
    {
        var lease = await profile.AcquireAsync(cancellationToken);
        try
        {
            // Checked again here, because a deletion may have run while this waited.
            if (!profile.Exists)
            {
                throw new BrowserSessionException(BrowserSessionError.NoSession);
            }

            var environment = await profile.OpenAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return new GeminiHiddenPage(
                await environment.CreateCoreWebView2ControllerAsync(MessageOnlyParent), lease);
        }
        catch (WebView2RuntimeNotFoundException exception)
        {
            lease.Dispose();
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable, exception);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public Task<IReadOnlyList<BrowserCookieRecord>> ReadCookiesAsync() =>
        WebViewCookies.ReadAsync(_controller.CoreWebView2, BrowserSessionProvider.Gemini);

    public async Task<string> NavigateAsync(Uri page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var core = _controller.CoreWebView2;
        var completed = new TaskCompletionSource<bool>();
        void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e) =>
            completed.TrySetResult(e.IsSuccess);

        core.NavigationCompleted += OnCompleted;
        try
        {
            core.Navigate(page.AbsoluteUri);
            var isLoaded = await completed.Task.WaitAsync(cancellationToken);
            if (_blockedAddress is { } blocked)
            {
                return blocked;
            }

            return isLoaded ? core.Source : throw new BrowserSessionException(BrowserSessionError.Unreadable);
        }
        finally
        {
            core.NavigationCompleted -= OnCompleted;
        }
    }

    public void Dispose()
    {
        try
        {
            _guard.Dispose();
            _controller.Close();
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // A browser that already ended needs no closing.
        }
        finally
        {
            _lease.Dispose();
        }
    }

    private static void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e) =>
        e.Handled = true;
}
