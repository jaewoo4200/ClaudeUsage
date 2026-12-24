namespace ClaudeUsage.Windows.Services;

public enum NotificationAuthorization
{
    /// <summary>Windows did not say whether notifications are allowed.</summary>
    NotDetermined,
    Denied,
    Authorized,
}

/// <param name="Authorization">Whether the app may send notifications.</param>
/// <param name="AlertsEnabled">Whether an allowed notification is also shown as a banner.</param>
public sealed record NotificationPermission(NotificationAuthorization Authorization, bool AlertsEnabled)
{
    public static NotificationPermission Unknown { get; } =
        new(NotificationAuthorization.NotDetermined, AlertsEnabled: false);

    public static NotificationPermission Allowed { get; } =
        new(NotificationAuthorization.Authorized, AlertsEnabled: true);

    public static NotificationPermission Blocked { get; } =
        new(NotificationAuthorization.Denied, AlertsEnabled: false);
}

/// <param name="Id">Unique for each notification, so one never replaces another.</param>
/// <param name="Group">Common to all notifications of one source.</param>
/// <param name="Title">First line.</param>
/// <param name="Body">One or more lines separated by a line feed.</param>
public sealed record UsageNotificationRequest(string Id, string Group, string Title, string Body);

/// <summary>The operating system side of notifications.</summary>
public interface IUsageNotificationClient
{
    /// <summary>Only reads. It never asks the user and never registers the app.</summary>
    Task<NotificationPermission> GetPermissionAsync();

    /// <returns>True when notifications are allowed afterwards.</returns>
    /// <exception cref="NotificationClientException">Windows could not process the request.</exception>
    Task<bool> RequestAuthorizationAsync();

    /// <exception cref="NotificationClientException">Windows did not accept the notification.</exception>
    Task SendAsync(UsageNotificationRequest request);

    /// <exception cref="NotificationClientException">Windows Settings could not be opened.</exception>
    void OpenSystemSettings();
}

/// <summary>
/// Shows nothing and touches nothing in Windows. For screenshots and smoke tests, which must
/// leave no trace on the PC.
/// </summary>
public sealed class SilentUsageNotificationClient : IUsageNotificationClient
{
    public Task<NotificationPermission> GetPermissionAsync() =>
        Task.FromResult(NotificationPermission.Allowed);

    public Task<bool> RequestAuthorizationAsync() => Task.FromResult(true);

    public Task SendAsync(UsageNotificationRequest request) => Task.CompletedTask;

    public void OpenSystemSettings()
    {
    }
}

/// <summary>A failure with a short diagnostic code and no notification content.</summary>
public sealed class NotificationClientException : Exception
{
    public NotificationClientException(string domain, string code, Exception? innerException = null)
        : base($"{domain} {code}", innerException)
    {
        Domain = domain;
        Code = code;
    }

    public string Domain { get; }

    public string Code { get; }

    public static NotificationClientException From(string domain, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return FromResult(domain, exception.HResult, exception);
    }

    public static NotificationClientException FromResult(
        string domain,
        int result,
        Exception? innerException = null) =>
        new(domain, $"0x{result:X8}", innerException);
}
