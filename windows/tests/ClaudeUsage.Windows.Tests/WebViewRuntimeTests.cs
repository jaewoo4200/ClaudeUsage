using System.IO;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Runs only when CLAUDEUSAGE_WEBVIEW_TESTS is 1, because it starts the installed WebView2
/// runtime. Every host name resolves to this PC, so no page is ever requested from a server.
/// </summary>
public sealed class WebViewRuntimeTests
{
    [WebViewFact]
    public void AHiddenPageReadsStoredCookiesAndReportsAPageThatDoesNotLoad() => ConnectUiThread.Run(async () =>
    {
        using var folder = new TemporaryFolder();
        var profile = new GeminiWebViewProfile(folder.PathOf("gemini"), CreateOfflineEnvironmentAsync);
        var expires = DateTime.UtcNow.AddDays(30);
        await SeedAsync(profile, expires);

        using (var page = await GeminiHiddenPage.OpenAsync(profile, CancellationToken.None))
        {
            var cookies = await page.ReadCookiesAsync();

            Assert.Equal(["HSID", "SID"], cookies.Select(cookie => cookie.Name).Order(StringComparer.Ordinal));
            var session = cookies.Single(cookie => cookie.Name == "SID");
            Assert.Equal((".google.com", "/", "fixture"), (session.Domain, session.Path, session.Value));
            Assert.False(session.IsHostOnly);
            Assert.True(session.IsSecure);
            Assert.InRange((session.Expires!.Value - expires).TotalSeconds, -2, 2);
            Assert.True(cookies.Single(cookie => cookie.Name == "HSID").IsHostOnly);
            Assert.Equal(
                "SID=fixture",
                BrowserCookieHeader.Build(cookies, BrowserSessionProvider.Gemini, DateTimeOffset.UtcNow)
                    .Split("; ").Single(part => part.StartsWith("SID=", StringComparison.Ordinal)));

            var exception = await Assert.ThrowsAsync<BrowserSessionException>(() =>
                page.NavigateAsync(new Uri("https://gemini.google.com/usage"), CancellationToken.None));
            Assert.Equal(BrowserSessionError.Unreadable, exception.Error);

            Assert.Equal(
                "https://example.com/",
                await page.NavigateAsync(new Uri("https://example.com/"), CancellationToken.None));
        }

        Assert.True(await profile.DeleteAsync());
        Assert.False(profile.Exists);
        var missing = await Assert.ThrowsAsync<BrowserSessionException>(() =>
            GeminiHiddenPage.OpenAsync(profile, CancellationToken.None));
        Assert.Equal(BrowserSessionError.NoSession, missing.Error);
    });

    internal static Task<CoreWebView2Environment> CreateOfflineEnvironmentAsync(string userDataFolder) =>
        CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder,
            new CoreWebView2EnvironmentOptions("--host-resolver-rules=\"MAP * 127.0.0.1:9\""));

    private static async Task SeedAsync(GeminiWebViewProfile profile, DateTime expires)
    {
        using var lease = await profile.AcquireAsync(CancellationToken.None);
        var environment = await profile.OpenAsync();
        var controller = await environment.CreateCoreWebView2ControllerAsync(GeminiHiddenPage.MessageOnlyParent);
        var exited = new TaskCompletionSource();
        environment.BrowserProcessExited += (_, _) => exited.TrySetResult();
        var manager = controller.CoreWebView2.CookieManager;
        Add("SID", ".google.com");
        Add("HSID", "gemini.google.com");
        Add("analytics", ".google.com");
        Add("SSID", "accounts.google.com");
        Assert.Equal(3, (await manager.GetCookiesAsync("https://gemini.google.com/")).Count);
        controller.Close();
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(20));

        void Add(string name, string domain)
        {
            var cookie = manager.CreateCookie(name, "fixture", domain, "/");
            cookie.IsSecure = true;
            cookie.Expires = expires;
            manager.AddOrUpdateCookie(cookie);
        }
    }
}

internal sealed class WebViewFactAttribute : FactAttribute
{
    public WebViewFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CLAUDEUSAGE_WEBVIEW_TESTS") != "1")
        {
            Skip = "Set CLAUDEUSAGE_WEBVIEW_TESTS=1 to start the WebView2 runtime.";
        }
    }
}
