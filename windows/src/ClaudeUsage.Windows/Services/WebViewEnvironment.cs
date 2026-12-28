using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Services;

internal enum WebViewPageOutcome
{
    /// <summary>A page is visible, even when the server answered with an HTTP error.</summary>
    Shown,
    Failed,

    /// <summary>Another navigation or the navigation limits ended it, which is not a failure.</summary>
    Abandoned,
}

internal static class WebViewEnvironment
{
    /// <summary>Starts the installed WebView2 runtime with its default options.</summary>
    /// <param name="userDataFolder">Holds the browser's cookies. Every use has its own folder.</param>
    internal static Task<CoreWebView2Environment> CreateAsync(string userDataFolder) =>
        CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder);

    internal static WebViewPageOutcome OutcomeOf(CoreWebView2NavigationCompletedEventArgs navigation)
    {
        if (navigation.IsSuccess || navigation.HttpStatusCode > 0)
        {
            return WebViewPageOutcome.Shown;
        }

        return navigation.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled
            ? WebViewPageOutcome.Abandoned
            : WebViewPageOutcome.Failed;
    }
}

internal static class WebViewFailure
{
    /// <summary>What a missing, closing or refused WebView2 throws.</summary>
    internal static bool IsExpected(Exception exception) =>
        exception is InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or COMException
            or WebView2RuntimeNotFoundException;
}
