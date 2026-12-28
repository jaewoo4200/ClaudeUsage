using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Windows.UI.Notifications;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Sends notifications through <c>Windows.UI.Notifications</c>. Windows has no permission prompt
/// for desktop apps, so the per-app switch in Windows Settings plays that role.
/// </summary>
public sealed class ToastUsageNotificationClient : IUsageNotificationClient
{
    private const string ToastDomain = "Toast";
    private const string SettingsAddress = "ms-settings:notifications";

    /// <summary>Windows has no switch yet for an app that never sent a notification.</summary>
    private const int ElementNotFound = unchecked((int)0x80070490);

    /// <summary>
    /// Windows reports a rejected toast by an event. When none arrives in this time the toast
    /// counts as submitted; whether it was seen is not known.
    /// </summary>
    private static readonly TimeSpan FailureGrace = TimeSpan.FromMilliseconds(500);

    private readonly IToastPlatform _platform;
    private readonly IToastAppRegistration? _registration;
    private readonly Action _activated;
    private readonly Action<string> _openAddress;
    private readonly TimeProvider _time;

    /// <param name="platform">The Windows notification API.</param>
    /// <param name="registration">Null when the app has a package identity.</param>
    /// <param name="activated">Called on the sender's thread when the user clicks a toast.</param>
    /// <param name="openAddress">Opens a Windows Settings page.</param>
    /// <param name="time">Clock for the wait after sending.</param>
    internal ToastUsageNotificationClient(
        IToastPlatform platform,
        IToastAppRegistration? registration,
        Action activated,
        Action<string> openAddress,
        TimeProvider? time = null)
    {
        _platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _registration = registration;
        _activated = activated ?? throw new ArgumentNullException(nameof(activated));
        _openAddress = openAddress ?? throw new ArgumentNullException(nameof(openAddress));
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Creates the client for a portable or an MSIX build. Nothing is registered yet.</summary>
    /// <param name="activated">Called on the UI thread when the user clicks a toast.</param>
    public static ToastUsageNotificationClient Create(Action activated)
    {
        var isPackaged = PackageIdentityDetector.HasPackageIdentity();
        return new ToastUsageNotificationClient(
            new WindowsToastPlatform(isPackaged ? null : PortableToastAppRegistration.AppUserModelId),
            isPackaged
                ? null
                : new PortableToastAppRegistration(
                    new CurrentUserAppUserModelIdStore(),
                    Path.Combine(SettingsStore.SettingsDirectory, "notification-icon.png"),
                    AppIconImage.ToPng),
            activated,
            static address => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }));
    }

    public Task<NotificationPermission> GetPermissionAsync() => Task.Run(ReadPermission);

    public async Task<bool> RequestAuthorizationAsync()
    {
        try
        {
            _registration?.EnsureRegistered();
            var permission = await Task.Run(ReadPermission);
            return permission.Authorization == NotificationAuthorization.Authorized;
        }
        catch (Exception exception)
        {
            throw NotificationClientException.From(ToastDomain, exception);
        }
    }

    public async Task SendAsync(UsageNotificationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = SynchronizationContext.Current;
        var failure = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var message = new ToastMessage(
            ToastContent.Build(request.Title, request.Body),
            request.Id,
            request.Group);
        try
        {
            _registration?.EnsureRegistered();
            await Task.Run(() => _platform.Show(
                message,
                () => NotifyActivated(context),
                result => failure.TrySetResult(result)));
        }
        catch (Exception exception)
        {
            throw NotificationClientException.From(ToastDomain, exception);
        }

        if (await Task.WhenAny(failure.Task, Task.Delay(FailureGrace, _time)) == failure.Task)
        {
            throw NotificationClientException.FromResult(ToastDomain, await failure.Task);
        }
    }

    public void OpenSystemSettings()
    {
        try
        {
            _openAddress(SettingsAddress);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or Win32Exception or FileNotFoundException)
        {
            throw NotificationClientException.From("Settings", exception);
        }
    }

    private NotificationPermission ReadPermission()
    {
        try
        {
            return _platform.ReadSetting() switch
            {
                NotificationSetting.Enabled => NotificationPermission.Allowed,
                NotificationSetting.DisabledForApplication
                    or NotificationSetting.DisabledForUser
                    or NotificationSetting.DisabledByGroupPolicy
                    or NotificationSetting.DisabledByManifest => NotificationPermission.Blocked,
                _ => NotificationPermission.Unknown,
            };
        }
        catch (Exception exception) when (exception.HResult == ElementNotFound)
        {
            return NotificationPermission.Allowed;
        }
    }

    private void NotifyActivated(SynchronizationContext? context)
    {
        if (context is null)
        {
            _activated();
            return;
        }

        context.Post(static state => ((Action)state!)(), _activated);
    }
}
