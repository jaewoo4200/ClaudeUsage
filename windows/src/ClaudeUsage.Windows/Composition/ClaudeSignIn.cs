using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Composition;

/// <summary>Opens the one Claude sign-in window and signs out. UI thread only.</summary>
internal sealed class ClaudeSignIn(AppServices services, AppDialogs dialogs)
{
    private readonly CancellationTokenSource _lifetime = new();
    private ClaudeLoginWindow? _window;
    private Task _staleProfileCleanUp = Task.CompletedTask;
    private bool _isOpening;

    /// <summary>Removes sign-in browser data an earlier run could not delete.</summary>
    public void CleanUpStaleProfiles() => _staleProfileCleanUp = CleanUpStaleProfilesAsync();

    public async Task OpenAsync()
    {
        if (_window is { IsVisible: true } open)
        {
            WindowActivationPolicy.RestoreAndActivate(open);
            return;
        }

        if (_isOpening || _lifetime.IsCancellationRequested)
        {
            return;
        }

        _isOpening = true;
        try
        {
            await _staleProfileCleanUp;
            if (!_lifetime.IsCancellationRequested)
            {
                Show();
            }
        }
        finally
        {
            _isOpening = false;
        }
    }

    /// <summary>Deletes the saved session, and the sign-in window's browser data if it is open.</summary>
    public async Task SignOutAsync()
    {
        var isBrowserClean = await TryCloseForSignOutAsync();
        try
        {
            // Always clear the saved session, even when the browser data could not be removed.
            await services.Refresher.SignOutClaudeAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            dialogs.Fail("App.ClaudeSessionDeleteTitle", "App.ClaudeSessionDeleteDetail");
            return;
        }

        if (!isBrowserClean)
        {
            dialogs.Warn("App.ClaudeDisconnectedTitle", "App.ClaudeBrowserCleanupDetail");
        }
    }

    /// <summary>Closes the window and waits until its browser data is gone.</summary>
    public async Task CloseAsync()
    {
        await _lifetime.CancelAsync();
        await _staleProfileCleanUp;
        if (_window is { } window)
        {
            await window.CancelLoginAndCloseAsync();
        }
    }

    /// <summary>Closes the window without waiting, for an exit that cannot be delayed.</summary>
    public void Abandon()
    {
        _lifetime.Cancel();
        _window?.CancelLoginAndClose();
    }

    private void Show()
    {
        // Signing in to a hidden service would look like nothing happened.
        services.Settings.SetProviderVisible(UsageProvider.Claude, true);
        var window = new ClaudeLoginWindow(
            services.ClaudeSession,
            services.Settings,
            services.BrowserSessions.CreateClaudeImport(services.Claude.FetchSnapshotAsync));
        window.LoginCompleted += (_, _) => _ = services.Refresher.ClaudeSignedInAsync();
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_window, window))
            {
                _window = null;
            }
        };
        _window = window;
        window.Show();
        window.Activate();
    }

    private async Task<bool> TryCloseForSignOutAsync()
    {
        if (_window is not { } window)
        {
            return true;
        }

        try
        {
            await window.DisconnectAndCloseAsync();
            return true;
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or CryptographicException
                or InvalidOperationException
                or COMException)
        {
            return false;
        }
    }

    private async Task CleanUpStaleProfilesAsync()
    {
        try
        {
            await ClaudeLoginProfileCleanup.CleanupStaleProfilesAsync(_lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // The app is closing. The next start tries again.
        }
    }
}
