using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views;

/// <summary>Keeps at most one Gemini sign-in window. UI thread only.</summary>
internal sealed class GeminiSignIn(GeminiWebViewProfile profile, AppSettings settings) : IGeminiSignIn
{
    private GeminiSignInWindow? _window;

    public event EventHandler? SignedIn;

    public void Open(Uri page)
    {
        if (_window is { } open)
        {
            open.Navigate(page);
            WindowActivationPolicy.RestoreAndActivate(open);
            return;
        }

        var window = new GeminiSignInWindow(profile, settings, page);
        window.SignedIn += (_, _) => SignedIn?.Invoke(this, EventArgs.Empty);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_window, window))
            {
                _window = null;
            }
        };
        _window = window;
        window.Show();
        window.Activate();
    }

    public async Task<IReadOnlyList<BrowserCookieRecord>?> ReadCookiesAsync() =>
        _window is { } window ? await window.ReadCookiesAsync() : null;

    public async Task CloseAsync()
    {
        if (_window is { } window)
        {
            window.Close();
            await window.Released;
        }
    }
}
