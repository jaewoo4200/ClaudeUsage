using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Services;

internal enum WebViewBlock
{
    Page,
    Download,
}

/// <summary>
/// Limits an embedded browser to its sign-in pages. It adds no scripts, no host objects and no
/// browser arguments, and keeps the default user agent. Popups stay the owner's decision.
/// </summary>
internal sealed class WebViewGuard : IDisposable
{
    private readonly CoreWebView2 _core;
    private readonly Func<string?, bool> _isAllowed;
    private readonly Action<WebViewBlock, string?> _onBlocked;
    private bool _isDisposed;

    /// <param name="core">A browser that has not navigated yet.</param>
    /// <param name="isAllowed">Decides about every top-level page.</param>
    /// <param name="onBlocked">Receives the address of a blocked page, never a cookie.</param>
    internal WebViewGuard(
        CoreWebView2 core,
        Func<string?, bool> isAllowed,
        Action<WebViewBlock, string?> onBlocked)
    {
        _core = core ?? throw new ArgumentNullException(nameof(core));
        _isAllowed = isAllowed ?? throw new ArgumentNullException(nameof(isAllowed));
        _onBlocked = onBlocked ?? throw new ArgumentNullException(nameof(onBlocked));
        Restrict(core.Settings);
        core.DownloadStarting += Core_DownloadStarting;
        core.LaunchingExternalUriScheme += Core_LaunchingExternalUriScheme;
        core.NavigationStarting += Core_NavigationStarting;
        core.PermissionRequested += Core_PermissionRequested;
        core.ServerCertificateErrorDetected += Core_ServerCertificateErrorDetected;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        try
        {
            _core.DownloadStarting -= Core_DownloadStarting;
            _core.LaunchingExternalUriScheme -= Core_LaunchingExternalUriScheme;
            _core.NavigationStarting -= Core_NavigationStarting;
            _core.PermissionRequested -= Core_PermissionRequested;
            _core.ServerCertificateErrorDetected -= Core_ServerCertificateErrorDetected;
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException)
        {
            // The browser is already gone, and its handlers with it.
        }
    }

    private static void Restrict(CoreWebView2Settings settings)
    {
        settings.AreDevToolsEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.IsWebMessageEnabled = false;
    }

    private void Core_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!_isAllowed(e.Uri))
        {
            e.Cancel = true;
            _onBlocked(WebViewBlock.Page, e.Uri);
        }
    }

    private void Core_DownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        e.Cancel = true;
        e.Handled = true;
        _onBlocked(WebViewBlock.Download, null);
    }

    private void Core_LaunchingExternalUriScheme(
        object? sender,
        CoreWebView2LaunchingExternalUriSchemeEventArgs e)
    {
        e.Cancel = true;
        _onBlocked(WebViewBlock.Page, e.Uri);
    }

    private static void Core_PermissionRequested(
        object? sender,
        CoreWebView2PermissionRequestedEventArgs e)
    {
        e.State = CoreWebView2PermissionState.Deny;
        e.SavesInProfile = false;
        e.Handled = true;
    }

    private static void Core_ServerCertificateErrorDetected(
        object? sender,
        CoreWebView2ServerCertificateErrorDetectedEventArgs e) =>
        e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
}
