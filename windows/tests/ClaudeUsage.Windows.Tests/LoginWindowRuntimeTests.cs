using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Drives the real sign-in windows with pages invented here. Every host name resolves to this PC,
/// and each page comes from the test, so nothing is requested from a server. Runs only when
/// CLAUDEUSAGE_WEBVIEW_TESTS is 1.
/// </summary>
public sealed class LoginWindowRuntimeTests
{
    private static readonly AppSettings Settings = new() { Language = AppLanguage.English };

    [WebViewFact]
    public void ClaudePopupsAreRealWindowsAndTheSessionIsTakenOnlyAfterSigningIn() => ConnectUiThread.Run(async () =>
    {
        var store = new MemoryClaudeCookieStore();
        var window = ClaudeWindow(store);
        var core = await StartAsync(window);
        var status = (TextBlock)window.FindName("StatusText");
        await WaitAsync(() => status.Text == L10n.T("login_email_hint", AppLanguage.English), "the page loaded");

        await core.ExecuteScriptAsync("window.child = window.open('https://claude.ai/login/popup'); 1");
        await WaitAsync(() => window.Popups.Windows is [{ Browser: not null }], "the popup opened");
        var popup = window.Popups.Windows[0];
        Assert.Same(window, popup.Owner);
        Assert.Equal("true", await popup.Browser!.ExecuteScriptAsync("window.opener !== null"));
        Assert.Equal("false", await core.ExecuteScriptAsync("window.child === null || window.child.closed"));
        Assert.False(popup.Browser.Settings.AreDevToolsEnabled);
        Assert.All([core, popup.Browser], browser => Assert.True(browser.Profile.IsInPrivateModeEnabled));

        await core.ExecuteScriptAsync("for (let i = 0; i < 5; i++) window.open('about:blank'); 1");
        await WaitAsync(() => window.Popups.Windows.Count == 4, "four popups are open");
        await Task.Delay(500);
        Assert.Equal(4, window.Popups.Windows.Count);

        await popup.Browser.ExecuteScriptAsync("window.close(); 1");
        await WaitAsync(() => window.Popups.Windows.Count == 3, "the popup closed itself");
        window.Popups.CloseAll();
        Assert.Empty(window.Popups.Windows);
        await core.ExecuteScriptAsync("window.open('https://example.com/'); 1");
        await WaitAsync(
            () => status.Text == L10n.T("login_page_blocked", AppLanguage.English), "the other site was refused");
        Assert.Empty(window.Popups.Windows);

        AddCookie(core, "sessionKey", "fixture-session");
        AddCookie(core, "lastActiveOrg", "0f1e2d3c");
        AddCookie(core, "analytics", "drop");
        await Task.Delay(2_500);
        Assert.Null(store.Saved);

        core.Navigate("https://claude.ai/new");
        await WaitAsync(() => !window.IsVisible, "the window closed");
        Assert.Equal("sessionKey=fixture-session; lastActiveOrg=0f1e2d3c", store.Saved);
        Assert.True(window.LoginSucceeded);
    });

    [WebViewFact]
    public void ResettingEmptiesTheBrowserButKeepsTheSavedSession() => ConnectUiThread.Run(async () =>
    {
        var store = new MemoryClaudeCookieStore();
        await store.SaveAsync("sessionKey=saved");
        var window = ClaudeWindow(store);
        var core = await StartAsync(window);
        AddCookie(core, "sessionKey", "fixture-session");
        Assert.Single(await core.CookieManager.GetCookiesAsync("https://claude.ai"));

        Click(window, "ResetButton");

        var cookies = 1;
        for (var attempt = 0; attempt < 200 && cookies > 0; attempt++)
        {
            await Task.Delay(25);
            cookies = (await core.CookieManager.GetCookiesAsync("https://claude.ai")).Count;
        }

        Assert.Equal(0, cookies);
        Assert.Equal("sessionKey=saved", store.Saved);
        await window.CancelLoginAndCloseAsync();
        Assert.False(window.IsVisible);
        Assert.Equal("sessionKey=saved", store.Saved);
    });

    [WebViewFact]
    public void AGeminiSignInConfirmsItselfClosesAndLeavesTheSessionInTheProfile() => ConnectUiThread.Run(async () =>
    {
        using var folder = new TemporaryFolder();
        var profile = new GeminiWebViewProfile(
            folder.PathOf("gemini"), WebViewRuntimeTests.CreateOfflineEnvironmentAsync);
        var window = new GeminiSignInWindow(profile, Settings, new Uri("https://gemini.google.com/usage?authuser=0"));
        var signedIn = 0;
        window.SignedIn += (_, _) => signedIn++;
        var core = await StartAsync(window);
        var status = (TextBlock)window.FindName("StatusText");
        await WaitAsync(() => status.Text == "gemini.google.com", "the page loaded");
        Assert.Empty((await window.ReadCookiesAsync())!);

        core.Navigate("https://example.com/");
        await WaitAsync(
            () => status.Text == L10n.T("login_page_blocked", AppLanguage.English), "the other site was refused");
        await core.ExecuteScriptAsync("window.open('https://gemini.google.com/app'); 1");
        await WaitAsync(() => core.Source == "https://gemini.google.com/app", "the popup page opened in place");

        AddCookie(core, "SID", "fixture", ".google.com");
        await WaitAsync(
            () => status.Text == L10n.T("gemini_login_confirmed", AppLanguage.English), "the sign-in was noticed");
        await WaitAsync(() => !window.IsVisible, "the window closed itself");
        await window.Released.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, signedIn);

        using (var page = await GeminiHiddenPage.OpenAsync(profile, CancellationToken.None))
        {
            Assert.Equal("fixture", Assert.Single(await page.ReadCookiesAsync()).Value);
        }

        Assert.True(await profile.DeleteAsync());
    });

    private static ClaudeLoginWindow ClaudeWindow(IClaudeCookieStore store) => new(
        store, Settings, ConnectionFixtures.UnusedImport(), WebViewRuntimeTests.CreateOfflineEnvironmentAsync);

    /// <summary>
    /// Shows the window. Its first page cannot load without a network, so the test then supplies
    /// the pages and reloads.
    /// </summary>
    private static async Task<CoreWebView2> StartAsync(Window window)
    {
        window.ShowActivated = false;
        window.Show();
        var status = (TextBlock)window.FindName("StatusText");
        await WaitAsync(
            () => status.Text == "⚠️ " + L10n.T("login_page_failed", AppLanguage.English), "the first page failed");
        var core = ((WebView2)window.FindName("LoginWebView")).CoreWebView2;
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => e.Response = core.Environment.CreateWebResourceResponse(
            new MemoryStream(Encoding.UTF8.GetBytes("<!doctype html><title>Fixture</title><p>Fixture</p>")),
            200,
            "OK",
            "Content-Type: text/html; charset=utf-8");
        Click(window, "ReloadButton");
        return core;
    }

    private static void AddCookie(CoreWebView2 core, string name, string value, string domain = ".claude.ai")
    {
        var cookie = core.CookieManager.CreateCookie(name, value, domain, "/");
        cookie.IsSecure = true;
        cookie.Expires = DateTime.UtcNow.AddDays(30);
        core.CookieManager.AddOrUpdateCookie(cookie);
    }

    private static void Click(Window window, string name) =>
        ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static async Task WaitAsync(Func<bool> condition, string expectation)
    {
        for (var attempt = 0; attempt < 600; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail($"Timed out: {expectation}");
    }
}
