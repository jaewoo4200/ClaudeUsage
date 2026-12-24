using System.ComponentModel;
using System.Diagnostics;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Notifications;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Sends the alerts the user asked for and holds what the settings card shows about them,
/// ported from the macOS <c>UsageNotifications</c>. No method throws: a notification problem
/// must never look like a usage problem.
/// </summary>
/// <remarks>UI thread only. Awaits return there.</remarks>
public sealed class UsageNotificationService : IUsageAlerts, INotifyPropertyChanged, IDisposable
{
    private const int MaximumAlertsPerBanner = 4;
    private const string AppTitle = "ClaudeUsage";
    private static readonly PropertyChangedEventArgs EveryProperty = new(string.Empty);

    private readonly AppSettings _settings;
    private readonly IUsageNotificationClient _client;
    private readonly NotificationStateStore? _store;
    private readonly TimeProvider _time;
    private UsageAlertState _state;
    private Status _status = new();

    /// <param name="settings">Alert switches, service visibility and language.</param>
    /// <param name="client">The operating system side.</param>
    /// <param name="store">Null keeps the state in memory only, for screenshots and smoke tests.</param>
    /// <param name="time">Clock for the two-hour reset rule.</param>
    public UsageNotificationService(
        AppSettings settings,
        IUsageNotificationClient client,
        NotificationStateStore? store,
        TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _store = store;
        _time = time ?? TimeProvider.System;
        _state = store?.Load() ?? UsageAlertState.Empty;
        _settings.PropertyChanged += OnSettingsChanged;
    }

    /// <summary>Raised without a property name: every property may have changed.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    public NotificationAuthorization Authorization => _status.Permission.Authorization;

    public bool AuthorizationChecked => _status.IsChecked;

    /// <summary>False when notifications are allowed but banners are off.</summary>
    public bool AlertsEnabled => _status.Permission.AlertsEnabled;

    public bool IsRequestingAuthorization => _status.IsRequesting;

    public bool IsSendingTest => _status.IsSendingTest;

    public bool IsBusy => IsRequestingAuthorization || IsSendingTest;

    /// <summary>The settings card shows the request button only while this is true.</summary>
    public bool ShowsRequestButton =>
        AuthorizationChecked && Authorization == NotificationAuthorization.NotDetermined;

    public bool CanSendTest => !IsBusy && Authorization != NotificationAuthorization.Denied;

    public string PermissionText => L10n.T(PermissionKey, _settings.Language);

    public string? ErrorMessage => _status.Error?.Text(_settings.Language);

    public string? TestMessage => _status.Test?.Text(_settings.Language);

    private bool IsAllowed => Authorization == NotificationAuthorization.Authorized;

    private bool AnyAlertEnabled => _settings.UsageAlertsEnabled
        || _settings.ResetAlertsEnabled
        || _settings.ConnectionAlertsEnabled;

    private string PermissionKey => (AuthorizationChecked, Authorization, AlertsEnabled) switch
    {
        (false, _, _) => "notifications_checking",
        (_, NotificationAuthorization.Authorized, true) => "notifications_allowed",
        (_, NotificationAuthorization.Authorized, false) => "notifications_banners_off",
        (_, NotificationAuthorization.Denied, _) => "notifications_denied",
        _ => "notifications_not_requested",
    };

    /// <summary>Reads the permission once at launch.</summary>
    public void Start() => _ = RefreshAuthorizationAsync();

    /// <summary>Reads the permission again, for example when the user returns from Windows Settings.</summary>
    public async Task RefreshAuthorizationAsync()
    {
        var permission = await ReadPermissionAsync();
        Update(status => status with { Permission = permission, IsChecked = true });
    }

    /// <returns>True when notifications can be sent now. False also while a request is running.</returns>
    public async Task<bool> RequestAuthorizationAsync()
    {
        if (IsRequestingAuthorization)
        {
            return false;
        }

        Update(status => status with { IsRequesting = true, Error = null, Test = null });
        try
        {
            await RefreshAuthorizationAsync();
            if (Authorization != NotificationAuthorization.NotDetermined)
            {
                return IsAllowed;
            }

            var isGranted = await _client.RequestAuthorizationAsync();
            await RefreshAuthorizationAsync();
            return isGranted && IsAllowed;
        }
        catch (Exception exception)
        {
            await RefreshAuthorizationAsync();
            Record(exception, "notifications_permission_error");
            return false;
        }
        finally
        {
            Update(status => status with { IsRequesting = false });
        }
    }

    public async Task SendTestAsync()
    {
        if (IsBusy)
        {
            return;
        }

        Update(status => status with { IsSendingTest = true });
        try
        {
            if (await RequestAuthorizationAsync()
                && await SendAsync("notification-test", AppTitle, Text("notifications_test_body")))
            {
                Update(status => status with { Test = new LocalizedMessage("notifications_test_sent") });
            }
        }
        finally
        {
            Update(status => status with { IsSendingTest = false });
        }
    }

    public void OpenSystemSettings()
    {
        try
        {
            _client.OpenSystemSettings();
        }
        catch (NotificationClientException exception)
        {
            Record(exception, "notifications_permission_error");
        }
    }

    public async Task LoadedAsync(UsageProvider provider, IReadOnlyList<UsageDisplayMetric> metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        if (!AnyAlertEnabled)
        {
            return;
        }

        await RefreshAuthorizationAsync();
        if (!IsAllowed || !_settings.IsProviderVisible(provider))
        {
            return;
        }

        await ApplyAsync(provider, UsageAlertPolicy.Success(
            _state,
            provider,
            [.. metrics.Select(metric =>
                new AlertMetric(metric.Id, metric.Title, metric.Utilization, metric.ResetsAt))],
            _time.GetUtcNow(),
            _settings.UsageAlertsEnabled,
            _settings.ResetAlertsEnabled));
    }

    public async Task FailedAsync(UsageProvider provider, bool loginRequired)
    {
        if (!_settings.ConnectionAlertsEnabled || !_settings.IsProviderVisible(provider))
        {
            return;
        }

        await RefreshAuthorizationAsync();
        if (!IsAllowed || !_settings.IsProviderVisible(provider))
        {
            return;
        }

        await ApplyAsync(provider, UsageAlertPolicy.Failure(_state, provider, loginRequired));
    }

    public void Forget(UsageProvider provider) => Replace(UsageAlertPolicy.Forget(_state, provider));

    public void ForgetHiddenProviders() => Replace(Enum.GetValues<UsageProvider>()
        .Where(provider => !_settings.IsProviderVisible(provider))
        .Aggregate(_state, UsageAlertPolicy.Forget));

    public void Dispose() => _settings.PropertyChanged -= OnSettingsChanged;

    private async Task ApplyAsync(UsageProvider provider, UsageAlertDecision decision)
    {
        // Set before the await, so a second result for the same service cannot repeat the alert.
        _state = decision.State;
        if (!await DeliverAsync(provider, decision.Alerts))
        {
            // Nothing reached the user, so the next refresh has to be able to say it again.
            _state = UsageAlertPolicy.Forget(_state, provider);
        }

        _store?.Save(_state);
    }

    /// <summary>One banner for each service and refresh, even when several limits cross together.</summary>
    private async Task<bool> DeliverAsync(UsageProvider provider, IReadOnlyList<UsageAlert> alerts)
    {
        if (alerts.Count == 0)
        {
            return true;
        }

        return await SendAsync(
            $"usage-{provider.AlertKey()}",
            provider.AlertTitle(),
            string.Join('\n', alerts.Take(MaximumAlertsPerBanner).Select(Describe)));
    }

    private string Describe(UsageAlert alert) => alert.Kind switch
    {
        UsageAlertKind.Warning or UsageAlertKind.Critical => L10n.Format(
            "notifications_usage_body",
            _settings.Language,
            alert.Metric,
            alert.Utilization),
        UsageAlertKind.Reset => L10n.Format("notifications_reset_body", _settings.Language, alert.Metric),
        UsageAlertKind.Login => Text("notifications_login_body"),
        UsageAlertKind.Connection => Text("notifications_connection_body"),
        _ => throw new ArgumentOutOfRangeException(nameof(alert), alert.Kind, null),
    };

    private async Task<bool> SendAsync(string group, string title, string body)
    {
        try
        {
            await _client.SendAsync(new UsageNotificationRequest(
                $"{group}-{Guid.NewGuid():N}",
                group,
                title,
                body));
            Update(status => status with { Error = null });
            return true;
        }
        catch (Exception exception)
        {
            Record(exception, "notifications_delivery_error");
            return false;
        }
    }

    private async Task<NotificationPermission> ReadPermissionAsync()
    {
        try
        {
            return await _client.GetPermissionAsync();
        }
        catch (Exception exception)
        {
            Log(AsClientException(exception));
            return NotificationPermission.Unknown;
        }
    }

    private void Record(Exception exception, string messageKey)
    {
        var failure = AsClientException(exception);
        Log(failure);
        Update(status => status with { Error = new LocalizedMessage(messageKey, $" ({failure.Message})") });
    }

    private static NotificationClientException AsClientException(Exception exception) =>
        exception as NotificationClientException
        ?? NotificationClientException.From(exception.GetType().Name, exception);

    private static void Log(NotificationClientException failure) =>
        Debug.WriteLine($"Notification operation failed: {failure.Domain} code {failure.Code}");

    private void Replace(UsageAlertState state)
    {
        if (ReferenceEquals(state, _state))
        {
            return;
        }

        _state = state;
        _store?.Save(_state);
    }

    private string Text(string key) => L10n.T(key, _settings.Language);

    private void Update(Func<Status, Status> change)
    {
        var next = change(_status);
        if (next == _status)
        {
            return;
        }

        _status = next;
        PropertyChanged?.Invoke(this, EveryProperty);
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        var turnedOn = e.PropertyName switch
        {
            nameof(AppSettings.UsageAlertsEnabled) => _settings.UsageAlertsEnabled,
            nameof(AppSettings.ResetAlertsEnabled) => _settings.ResetAlertsEnabled,
            nameof(AppSettings.ConnectionAlertsEnabled) => _settings.ConnectionAlertsEnabled,
            _ => false,
        };
        if (turnedOn)
        {
            _ = RequestAuthorizationAsync();
        }

        if (e.PropertyName == nameof(AppSettings.Language))
        {
            PropertyChanged?.Invoke(this, EveryProperty);
        }
    }

    private sealed record Status(
        bool IsChecked = false,
        bool IsRequesting = false,
        bool IsSendingTest = false,
        LocalizedMessage? Error = null,
        LocalizedMessage? Test = null)
    {
        public NotificationPermission Permission { get; init; } = NotificationPermission.Unknown;
    }
}
