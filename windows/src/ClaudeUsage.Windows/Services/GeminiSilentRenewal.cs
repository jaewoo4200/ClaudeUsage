using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>An invisible browser on the app's own profile.</summary>
internal interface IGeminiHiddenPage : IDisposable
{
    Task<IReadOnlyList<BrowserCookieRecord>> ReadCookiesAsync();

    /// <summary>Loads a page and returns the address where it ended or was stopped.</summary>
    /// <exception cref="BrowserSessionException">The page did not load.</exception>
    Task<string> NavigateAsync(Uri page, CancellationToken cancellationToken);
}

/// <summary>
/// Lets Google renew the app's own Gemini session by opening the usage page once, out of sight.
/// It never clicks, types or shows a window, so a session that needs the user stays expired.
/// </summary>
internal sealed class GeminiSilentRenewal(
    Func<CancellationToken, Task<IGeminiHiddenPage>> open,
    TimeProvider time)
{
    internal static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
    internal static readonly TimeSpan RenewalWindow = TimeSpan.FromSeconds(5);

    private const string RenewedCookieName = "__Secure-1PSIDTS";
    private static readonly Uri UsagePage = new("https://gemini.google.com/usage");

    /// <summary>Reads what the profile holds now, without loading a page.</summary>
    internal async Task<IReadOnlyList<BrowserCookieRecord>> ReadStoredAsync(CancellationToken cancellationToken)
    {
        using var page = await open(cancellationToken);
        return await page.ReadCookiesAsync().WaitAsync(cancellationToken);
    }

    /// <exception cref="BrowserSessionException">Google asks for a sign-in, or the page did not load.</exception>
    internal async Task<IReadOnlyList<BrowserCookieRecord>> RenewAsync(CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(TotalTimeout, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            return await RenewCoreAsync(either.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BrowserSessionException(BrowserSessionError.Unreadable);
        }
    }

    private async Task<IReadOnlyList<BrowserCookieRecord>> RenewCoreAsync(CancellationToken cancellationToken)
    {
        using var page = await open(cancellationToken);
        var before = RenewedValue(await page.ReadCookiesAsync().WaitAsync(cancellationToken));
        var address = await page.NavigateAsync(UsagePage, cancellationToken);
        if (!GeminiNavigationPolicy.IsGeminiPage(address))
        {
            throw new BrowserSessionException(BrowserSessionError.NoSession);
        }

        var deadline = time.GetUtcNow() + RenewalWindow;
        while (true)
        {
            var cookies = await page.ReadCookiesAsync().WaitAsync(cancellationToken);
            if (RenewedValue(cookies) != before || time.GetUtcNow() >= deadline)
            {
                return cookies;
            }

            await Task.Delay(PollInterval, time, cancellationToken);
        }
    }

    private static string? RenewedValue(IEnumerable<BrowserCookieRecord> cookies) =>
        cookies.FirstOrDefault(cookie => cookie.Name == RenewedCookieName)?.Value;
}
