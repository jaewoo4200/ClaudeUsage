using Microsoft.Web.WebView2.Core;
using WebView2 = Microsoft.Web.WebView2.Wpf.WebView2;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// The browser of the Claude sign-in window and its popups. It keeps cookies in memory only, and a
/// popup can only answer a page of a browser that was started in the same way.
/// </summary>
internal static class InPrivateBrowser
{
    internal static Task StartInPrivateAsync(this WebView2 browser, CoreWebView2Environment environment)
    {
        var options = environment.CreateCoreWebView2ControllerOptions();
        options.IsInPrivateModeEnabled = true;
        return browser.EnsureCoreWebView2Async(environment, options);
    }
}
