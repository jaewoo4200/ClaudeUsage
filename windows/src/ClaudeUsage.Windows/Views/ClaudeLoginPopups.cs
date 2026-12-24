using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Services;
using Microsoft.Web.WebView2.Core;
using WebView2 = Microsoft.Web.WebView2.Wpf.WebView2;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// Windows for the pages that sign-in opens beside itself. They share the sign-in window's
/// browser, so a page can report back to the page that opened it and close itself afterwards.
/// </summary>
/// <param name="owner">The sign-in window. The popups stay above it and close with it.</param>
/// <param name="onLoaded">Receives the address after each page of a popup.</param>
/// <param name="onBlocked">Receives what a popup was not allowed to open.</param>
internal sealed class ClaudeLoginPopups(
    Window owner,
    Action<string?> onLoaded,
    Action<WebViewBlock, string?> onBlocked)
{
    internal const int MaximumCount = 4;

    private readonly List<ClaudeLoginPopupWindow> _windows = [];

    internal IReadOnlyList<ClaudeLoginPopupWindow> Windows => _windows;

    /// <summary>Answers a page's request for a new window. The page gets null when it is refused.</summary>
    internal async void Open(
        CoreWebView2Environment environment,
        CoreWebView2NewWindowRequestedEventArgs request)
    {
        request.Handled = true;
        if (!ClaudeLoginSecurityPolicy.IsAllowedNavigation(request.Uri))
        {
            onBlocked(WebViewBlock.Page, request.Uri);
            return;
        }

        if (_windows.Count >= MaximumCount)
        {
            return;
        }

        var popup = new ClaudeLoginPopupWindow { Owner = owner, ShowActivated = owner.IsActive };
        _windows.Add(popup);
        popup.Closed += (_, _) => _windows.Remove(popup);
        using var deferral = request.GetDeferral();
        try
        {
            popup.Show();
            var core = await popup.StartAsync(environment, onLoaded, onBlocked);
            core.NewWindowRequested += (_, nested) => Open(environment, nested);
            request.NewWindow = core;
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // The popup was closed while its browser started, or the browser ended.
            popup.Close();
        }
    }

    internal void CloseAll()
    {
        foreach (var popup in _windows.ToArray())
        {
            popup.Close();
        }
    }
}

/// <summary>One popup, 520 x 680 and resizable.</summary>
internal sealed class ClaudeLoginPopupWindow : Window
{
    private const double PreferredWidth = 520;
    private const double PreferredHeight = 680;
    private const double SmallestWidth = 360;
    private const double SmallestHeight = 420;

    private readonly WebView2 _browser = new();
    private WebViewGuard? _guard;

    internal ClaudeLoginPopupWindow()
    {
        Content = new Grid { Width = PreferredWidth, Height = PreferredHeight, Children = { _browser } };
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowInTaskbar = false;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(TitleProperty, "L.login_window_title");
        SetResourceReference(BackgroundProperty, "LoginWebSurfaceBrush");
        WindowCaption.FollowAppTheme(this);
        WindowWorkAreaSizingBehavior.SetPreferredClientWidth(this, PreferredWidth);
        WindowWorkAreaSizingBehavior.SetPreferredClientHeight(this, PreferredHeight);
        WindowWorkAreaSizingBehavior.SetMinimumClientWidth(this, SmallestWidth);
        WindowWorkAreaSizingBehavior.SetMinimumClientHeight(this, SmallestHeight);
        WindowWorkAreaSizingBehavior.SetIsEnabled(this, true);
    }

    internal CoreWebView2? Browser => _browser.CoreWebView2;

    /// <summary>Starts the browser without a page. The page that asked for the window supplies it.</summary>
    internal async Task<CoreWebView2> StartAsync(
        CoreWebView2Environment environment,
        Action<string?> onLoaded,
        Action<WebViewBlock, string?> onBlocked)
    {
        await _browser.StartInPrivateAsync(environment);
        var core = _browser.CoreWebView2
            ?? throw new InvalidOperationException("The popup closed before its browser started.");
        _guard = new WebViewGuard(core, ClaudeLoginSecurityPolicy.IsAllowedNavigation, onBlocked);
        core.WindowCloseRequested += (_, _) => Close();
        core.NavigationCompleted += (_, e) =>
        {
            if (WebViewEnvironment.OutcomeOf(e) == WebViewPageOutcome.Shown)
            {
                onLoaded(core.Source);
            }
        };
        return core;
    }

    protected override void OnClosed(EventArgs e)
    {
        _guard?.Dispose();
        _browser.Dispose();
        base.OnClosed(e);
    }
}
