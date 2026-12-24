using ClaudeUsage.Core.Browser;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Services;

internal static class WebViewCookies
{
    /// <summary>Reads the cookies this browser would send with the service's request.</summary>
    internal static async Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        CoreWebView2 core,
        BrowserSessionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(core);
        var scope = BrowserSessionScope.For(provider);
        var cookies = await core.CookieManager.GetCookiesAsync(scope.RequestUri.AbsoluteUri);
        return [.. cookies
            .Where(cookie => scope.CookieNames.Contains(cookie.Name))
            .Select(ToRecord)];
    }

    private static BrowserCookieRecord ToRecord(CoreWebView2Cookie cookie) => new(
        cookie.Domain,
        cookie.Name,
        cookie.Path,
        cookie.Value,
        cookie.IsSession ? null : new DateTimeOffset(cookie.Expires.ToUniversalTime()),
        cookie.IsSecure,
        IsHostOnly: !cookie.Domain.StartsWith('.'));
}
