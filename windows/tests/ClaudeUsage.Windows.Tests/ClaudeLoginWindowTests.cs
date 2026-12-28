using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;
using Microsoft.Web.WebView2.Core;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The sign-in windows without a browser: every one of them is refused.</summary>
public sealed class ClaudeLoginWindowTests
{
    private readonly MemoryClaudeCookieStore _store = new();
    private readonly FakeConnectionSource _source = new() { OnDiscover = _ => [FirefoxStore] };
    private readonly List<string> _validated = [];
    private Exception? _refusal;

    [Theory]
    [InlineData(AppLanguage.Korean, AppearanceMode.Light)]
    [InlineData(AppLanguage.Korean, AppearanceMode.Dark)]
    [InlineData(AppLanguage.English, AppearanceMode.Light)]
    [InlineData(AppLanguage.English, AppearanceMode.Dark)]
    public void TheToolbarHasTheMacPositionsInBothLanguages(
        AppLanguage language,
        AppearanceMode appearance) => ConnectUiThread.Run(() =>
    {
        var settings = Settings(language, appearance);
        var window = Window(settings);
        try
        {
            window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(settings));
            var toolbar = (Border)window.FindName("LoginToolbar");
            var surface = (Grid)window.FindName("LoginSurface");
            ConnectRendering.Layout(surface);

            Assert.Equal((520, 760), (surface.ActualWidth, surface.ActualHeight));
            Assert.Equal(78, toolbar.ActualHeight);
            Assert.Equal(new Rect(12, 11, 80, 24), Bounds(window, toolbar, "ReloadButton"));
            Assert.Equal(new Rect(98, 11, 165, 24), Bounds(window, toolbar, "BrowserConnectionButton"));
            Assert.Equal(new Rect(275, 11, 90, 24), Bounds(window, toolbar, "ResetButton"));
            var status = (TextBlock)window.FindName("StatusText");
            var statusBounds = Bounds(window, toolbar, "StatusText");
            Assert.Equal((12, 40), (statusBounds.Left, statusBounds.Top));
            Assert.InRange(statusBounds.Bottom, 41, 74);
            Assert.Equal(L10n.T("login_email_hint", language), status.PlainText());
            Assert.Equal($"↻ {L10n.T("login_reload", language)}", ((Button)window.FindName("ReloadButton")).Content);
            Assert.Equal(L10n.T("login_window_title", language), window.Title);

            Assert.True(ConnectRendering.Render(toolbar, $"login-toolbar-{language}-{appearance}") > 1_000);
        }
        finally
        {
            window.CancelLoginAndClose();
        }
    });

    [Theory]
    [InlineData(typeof(WebView2RuntimeNotFoundException), "login_runtime_missing")]
    [InlineData(typeof(InvalidOperationException), "login_start_failed")]
    public void ABrowserThatDoesNotStartIsExplainedAndTheTextFollowsTheLanguage(
        Type failure,
        string expectedKey) => ConnectUiThread.Run(async () =>
    {
        var settings = Settings(AppLanguage.English);
        var window = Window(settings, (Exception)Activator.CreateInstance(failure)!);
        Show(window);
        var status = (TextBlock)window.FindName("StatusText");

        await ConnectUiThread.WaitUntilAsync(
            () => status.Text == "⚠️ " + L10n.T(expectedKey, AppLanguage.English), "the failure is shown");
        settings.Language = AppLanguage.Korean;
        Assert.Equal("⚠️ " + L10n.T(expectedKey, AppLanguage.Korean), status.PlainText());

        window.Close();
        Assert.False(window.LoginSucceeded);
    });

    [Fact]
    public void TheSheetBlocksOnlyTheLoginWindowAndCancellingGivesItBack() => ConnectUiThread.Run(async () =>
    {
        var window = Window(Settings(AppLanguage.English));
        Show(window);
        var handle = new WindowInteropHelper(window).Handle;

        Click(window, "BrowserConnectionButton");

        var sheet = window.Sheet!;
        Assert.Same(window, sheet.Owner);
        Assert.Equal("Browser connection", sheet.Title);
        Assert.False(sheet.ShowInTaskbar);
        Assert.Equal(BrowserSessionProvider.Claude, sheet.Form.Model.Provider);
        Assert.False(IsWindowEnabled(handle));
        Assert.Equal(
            L10n.T("login_browser_hint", AppLanguage.English),
            ((TextBlock)window.FindName("StatusText")).Text);
        Click(window, "BrowserConnectionButton");
        Assert.Same(sheet, window.Sheet);

        await ConnectUiThread.SettleAsync();
        ConnectRendering.ById<Button>(sheet, "browser-connection-cancel")
            .RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        Assert.Null(window.Sheet);
        Assert.True(IsWindowEnabled(handle));
        Assert.True(window.IsVisible);
        window.Close();
        Assert.Null(_store.Saved);
    });

    [Fact]
    public void AnAcceptedSessionIsCheckedSavedAndClosesBothWindows() => ConnectUiThread.Run(async () =>
    {
        var window = Window(Settings(AppLanguage.English));
        var completed = 0;
        window.LoginCompleted += (_, _) => completed++;
        Show(window);
        Click(window, "BrowserConnectionButton");

        await ConnectManuallyAsync(window);

        await ConnectUiThread.WaitUntilAsync(() => !window.IsVisible, "the login window closed");
        Assert.Equal([$"sessionKey={ClaudeSession}"], _validated);
        Assert.Equal($"sessionKey={ClaudeSession}", _store.Saved);
        Assert.Equal(1, completed);
        Assert.True(window.LoginSucceeded);
        Assert.Null(window.Sheet);
        Assert.Empty(_source.Read);
    });

    [Fact]
    public void ARefusedOrUnsavedSessionKeepsTheSheetOpenAndSavesNothing() => ConnectUiThread.Run(async () =>
    {
        var window = Window(Settings(AppLanguage.English));
        Show(window);
        Click(window, "BrowserConnectionButton");
        var model = window.Sheet!.Form.Model;

        _refusal = new InvalidOperationException("private detail");
        await ConnectManuallyAsync(window);
        Assert.Equal("login_session_rejected", model.Message?.Key);
        Assert.Empty(model.Secret);

        _refusal = null;
        _store.SaveFailure = new UnauthorizedAccessException("private path");
        await ConnectManuallyAsync(window);
        Assert.Equal("login_keychain_error", model.Message?.Key);

        Assert.True(window.IsVisible);
        Assert.False(window.LoginSucceeded);
        Assert.Null(_store.Saved);
        window.CancelLoginAndClose();
        Assert.Null(window.Sheet);
        Assert.Empty(model.Secret);
    });

    [Fact]
    public void SigningOutClearsTheSavedSessionButClosingDoesNot() => ConnectUiThread.Run(async () =>
    {
        await _store.SaveAsync("sessionKey=saved");
        var closed = Window(Settings(AppLanguage.English));
        Show(closed);
        await closed.CancelLoginAndCloseAsync();
        Assert.Equal("sessionKey=saved", _store.Saved);
        Assert.False(closed.IsVisible);

        var signedOut = Window(Settings(AppLanguage.English));
        Show(signedOut);
        await signedOut.DisconnectAndCloseAsync();

        Assert.Null(_store.Saved);
        Assert.False(signedOut.IsVisible);
    });

    private static async Task ConnectManuallyAsync(ClaudeLoginWindow window)
    {
        var model = window.Sheet!.Form.Model;
        model.Manual = true;
        model.Secret = ClaudeSession;
        model.Consent = true;
        await model.ConnectAsync();
    }

    private ClaudeLoginWindow Window(AppSettings settings, Exception? startFailure = null)
    {
        var import = new ClaudeSessionImport(_source, new BrowserSessionImporter(_source), (header, _) =>
        {
            _validated.Add(header);
            return _refusal is null ? Task.CompletedTask : Task.FromException(_refusal);
        });
        var window = new ClaudeLoginWindow(
            _store,
            settings,
            import,
            _ => Task.FromException<CoreWebView2Environment>(
                startFailure ?? new InvalidOperationException("No browser starts in this test.")));
        window.Resources.MergedDictionaries.Add(ConnectRendering.Resources(settings));
        return window;
    }

    private static void Show(Window window)
    {
        window.ShowActivated = false;
        window.Show();
    }

    private static AppSettings Settings(
        AppLanguage language,
        AppearanceMode appearance = AppearanceMode.Light) => new()
    {
        Language = language,
        Appearance = appearance,
        Theme = ThemeKind.Daangn,
    };

    private static void Click(ClaudeLoginWindow window, string name) =>
        ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static Rect Bounds(ClaudeLoginWindow window, Visual toolbar, string name)
    {
        var element = (FrameworkElement)window.FindName(name);
        return element.TransformToAncestor(toolbar)
            .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(nint window);
}
