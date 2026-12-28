using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The Gemini sign-in window without a browser.</summary>
public sealed class GeminiSignInWindowTests : IDisposable
{
    private static readonly Uri Page = new("https://gemini.google.com/usage?authuser=0");

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(AppLanguage.Korean, AppearanceMode.Light)]
    [InlineData(AppLanguage.Korean, AppearanceMode.Dark)]
    [InlineData(AppLanguage.English, AppearanceMode.Light)]
    [InlineData(AppLanguage.English, AppearanceMode.Dark)]
    public void EveryStatusFitsTheToolbar(
        AppLanguage language,
        AppearanceMode appearance) => ConnectUiThread.Run(() =>
    {
        var settings = new AppSettings { Language = language, Appearance = appearance, Theme = ThemeKind.Daangn };
        var window = Window(settings);
        window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(settings));
        var surface = (Grid)window.FindName("LoginSurface");
        var toolbar = (Border)window.FindName("LoginToolbar");
        var status = (TextBlock)window.FindName("StatusText");
        Assert.Equal(L10n.T("loading_status", language), status.PlainText());

        foreach (var key in new[]
                 {
                     "gemini_login_confirmed", "gemini_login_refused", "login_runtime_missing",
                     "login_start_failed", "login_page_failed", "login_page_blocked", "login_download_blocked",
                 })
        {
            WholeWordText.SetText(status, "⚠️ " + L10n.T(key, language));
            ConnectRendering.Layout(surface);

            Assert.Equal((520, 760), (surface.ActualWidth, surface.ActualHeight));
            var untrimmed = new TextBlock
            {
                Text = status.Text,
                FontFamily = status.FontFamily,
                FontSize = status.FontSize,
                TextWrapping = TextWrapping.Wrap,
            };
            untrimmed.Measure(new System.Windows.Size(status.ActualWidth, double.PositiveInfinity));
            Assert.True(untrimmed.DesiredSize.Height <= status.MaxHeight, $"{key} is cut off in {language}.");
            ConnectRendering.Render(toolbar, $"gemini-login-{language}-{appearance}-{key}");
        }

        window.Close();
    });

    [Theory]
    [InlineData(typeof(WebView2RuntimeNotFoundException), "login_runtime_missing")]
    [InlineData(typeof(InvalidOperationException), "login_start_failed")]
    public void ABrowserThatDoesNotStartIsExplainedAndFreesTheProfile(
        Type failure,
        string expectedKey) => ConnectUiThread.Run(async () =>
    {
        var settings = new AppSettings { Language = AppLanguage.English };
        var profile = Profile((Exception)Activator.CreateInstance(failure)!);
        var window = Window(settings, profile);
        window.ShowActivated = false;
        window.Show();
        var status = (TextBlock)window.FindName("StatusText");

        await window.Released.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal("⚠️ " + L10n.T(expectedKey, AppLanguage.English), status.Text);
        Assert.True(window.IsVisible);
        Assert.Null(await window.ReadCookiesAsync());
        using (await profile.AcquireAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token))
        {
            window.Close();
        }
    });

    [Fact]
    public void AWindowClosedWhileItWaitsForTheProfileLetsGo() => ConnectUiThread.Run(async () =>
    {
        var profile = Profile(new InvalidOperationException("No browser starts in this test."));
        var signIn = new GeminiSignIn(profile, new AppSettings { Language = AppLanguage.English });
        Assert.Null(await signIn.ReadCookiesAsync());
        var window = Window(new AppSettings { Language = AppLanguage.English }, profile);
        window.ShowActivated = false;
        using (await profile.AcquireAsync(CancellationToken.None))
        {
            window.Show();
            await ConnectUiThread.SettleAsync();
            Assert.False(window.Released.IsCompleted);

            window.Close();
            await window.Released.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Assert.True(await profile.DeleteAsync());
    });

    [Fact]
    public void ServicesRouteEachBrowserToItsOwnSource() => ConnectUiThread.Run(async () =>
    {
        var profile = Profile(new InvalidOperationException("No browser starts in this test."));
        var services = new BrowserSessionServices(
            new AppSettings { Language = AppLanguage.Korean },
            profile,
            new FirefoxProfileCatalog([_folder.PathOf("no-firefox")]),
            new FirefoxCookieReader(_folder.PathOf("copies")),
            new FirefoxLauncher(() => null, _ => throw new InvalidOperationException("Nothing starts here.")));

        var store = Assert.Single(services.Source.Discover(BrowserNames.App));
        Assert.Equal("ClaudeUsage 로그인 창", store.Label);
        Assert.Empty(services.Source.Discover(BrowserNames.Firefox));
        var missing = await Assert.ThrowsAsync<BrowserSessionException>(() => services.Importer.ReadCookieHeaderAsync(
            store, BrowserSessionProvider.Gemini, hasConsent: true, allowInteraction: true));
        Assert.Equal(BrowserSessionError.NoSession, missing.Error);
        var notInstalled = Assert.Throws<BrowserSessionException>(() =>
            services.Source.OpenLogin(null, BrowserSessionProvider.Claude, 0));
        Assert.Equal(BrowserSessionError.BrowserUnavailable, notInstalled.Error);

        System.IO.Directory.CreateDirectory(profile.Folder);
        await services.CleanUpAsync();
        Assert.False(profile.Exists);
    });

    private GeminiSignInWindow Window(AppSettings settings, GeminiWebViewProfile? profile = null) =>
        new(profile ?? Profile(new InvalidOperationException()), settings, Page);

    private GeminiWebViewProfile Profile(Exception startFailure) => new(
        _folder.PathOf("gemini"),
        _ => Task.FromException<CoreWebView2Environment>(startFailure));
}
