using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Stands in for Windows. It starts like macOS: nobody was asked for permission yet.</summary>
internal sealed class FakeNotificationClient : IUsageNotificationClient
{
    public NotificationPermission Permission { get; set; } = NotificationPermission.Unknown;

    public Exception? PermissionError { get; set; }

    public Exception? RequestError { get; set; }

    public Exception? DeliveryError { get; set; }

    public Exception? SettingsError { get; set; }

    public bool GrantsPermission { get; set; } = true;

    /// <summary>When set, a permission request stays open until this completes.</summary>
    public TaskCompletionSource<bool>? PendingRequest { get; set; }

    public int PermissionReads { get; private set; }

    public int RequestCount { get; private set; }

    public int SettingsOpened { get; private set; }

    public List<UsageNotificationRequest> Sent { get; } = [];

    public static FakeNotificationClient Allowed() => new() { Permission = NotificationPermission.Allowed };

    public Task<NotificationPermission> GetPermissionAsync()
    {
        PermissionReads++;
        return PermissionError is { } error
            ? Task.FromException<NotificationPermission>(error)
            : Task.FromResult(Permission);
    }

    public Task<bool> RequestAuthorizationAsync()
    {
        RequestCount++;
        if (RequestError is { } error)
        {
            return Task.FromException<bool>(error);
        }

        if (PendingRequest is { } pending)
        {
            return pending.Task;
        }

        Permission = GrantsPermission ? NotificationPermission.Allowed : NotificationPermission.Blocked;
        return Task.FromResult(GrantsPermission);
    }

    public Task SendAsync(UsageNotificationRequest request)
    {
        if (DeliveryError is { } error)
        {
            return Task.FromException(error);
        }

        Sent.Add(request);
        return Task.CompletedTask;
    }

    public void OpenSystemSettings()
    {
        SettingsOpened++;
        if (SettingsError is { } error)
        {
            throw error;
        }
    }
}
