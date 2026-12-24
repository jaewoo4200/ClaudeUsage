using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Mirrors the macOS <c>NotificationPermissionTests</c>.</summary>
public sealed class NotificationPermissionTests
{
    private readonly FakeNotificationClient _client = new();
    private readonly AppSettings _settings = new() { Language = AppLanguage.English };

    [Fact]
    public async Task TheTestButtonRequestsPermissionBeforeSubmitting()
    {
        using var notifications = Service();

        await notifications.SendTestAsync();

        Assert.Equal(1, _client.RequestCount);
        var first = Assert.Single(_client.Sent);
        Assert.Equal("ClaudeUsage", first.Title);
        Assert.Equal("ClaudeUsage notifications are ready.", first.Body);
        Assert.Equal(NotificationAuthorization.Authorized, notifications.Authorization);
        Assert.Equal("Test notification submitted to Windows.", notifications.TestMessage);
        Assert.Null(notifications.ErrorMessage);
        Assert.False(notifications.IsSendingTest);

        await notifications.SendTestAsync();

        Assert.Equal(1, _client.RequestCount);
        Assert.Equal(2, _client.Sent.Count);
        Assert.NotEqual(_client.Sent[0].Id, _client.Sent[1].Id);
    }

    [Fact]
    public async Task DeniedPermissionDoesNotRetryOrSubmit()
    {
        _client.Permission = NotificationPermission.Blocked;
        using var notifications = Service();

        await notifications.SendTestAsync();

        Assert.Equal(0, _client.RequestCount);
        Assert.Empty(_client.Sent);
        Assert.Equal(NotificationAuthorization.Denied, notifications.Authorization);
        Assert.Null(notifications.TestMessage);
        Assert.False(notifications.CanSendTest);
    }

    [Fact]
    public async Task ARefusedRequestUpdatesTheStateWithoutClaimingDelivery()
    {
        _client.GrantsPermission = false;
        using var notifications = Service();

        await notifications.SendTestAsync();

        Assert.Equal(1, _client.RequestCount);
        Assert.Equal(NotificationAuthorization.Denied, notifications.Authorization);
        Assert.Empty(_client.Sent);
        Assert.Null(notifications.TestMessage);
    }

    [Fact]
    public async Task ARequestErrorStaysRetryableAndNamesItsCode()
    {
        _client.RequestError = new NotificationClientException("PermissionTest", "42");
        using var notifications = Service();

        await notifications.SendTestAsync();

        Assert.Equal(
            "Windows couldn't process the permission request. Check notification settings, then retry. (PermissionTest 42)",
            notifications.ErrorMessage);
        Assert.False(notifications.IsRequestingAuthorization);
        Assert.Empty(_client.Sent);

        _client.RequestError = null;
        await notifications.SendTestAsync();

        Assert.Equal(2, _client.RequestCount);
        Assert.Single(_client.Sent);
        Assert.Null(notifications.ErrorMessage);
    }

    [Fact]
    public async Task ADeliveryFailureIsNotReportedAsSuccess()
    {
        _client.Permission = NotificationPermission.Allowed;
        _client.DeliveryError = new NotificationClientException("DeliveryTest", "7");
        using var notifications = Service();

        await notifications.SendTestAsync();

        Assert.Contains("(DeliveryTest 7)", notifications.ErrorMessage, StringComparison.Ordinal);
        Assert.Null(notifications.TestMessage);
        Assert.False(notifications.IsBusy);
    }

    [Fact]
    public async Task RefreshReflectsChangesMadeInWindowsSettingsWithoutAsking()
    {
        using var notifications = Service();
        Assert.False(notifications.AuthorizationChecked);

        await notifications.RefreshAuthorizationAsync();
        Assert.True(notifications.AuthorizationChecked);

        _client.Permission = new NotificationPermission(
            NotificationAuthorization.Authorized,
            AlertsEnabled: false);
        await notifications.RefreshAuthorizationAsync();

        Assert.Equal(NotificationAuthorization.Authorized, notifications.Authorization);
        Assert.False(notifications.AlertsEnabled);
        Assert.Equal(0, _client.RequestCount);
    }

    [Fact]
    public async Task ConcurrentClicksDoNotCreateDuplicateRequests()
    {
        _client.PendingRequest = new TaskCompletionSource<bool>();
        using var notifications = Service();

        var first = notifications.SendTestAsync();
        Assert.True(notifications.IsSendingTest);
        Assert.True(notifications.IsRequestingAuthorization);
        await notifications.SendTestAsync();
        Assert.False(await notifications.RequestAuthorizationAsync());
        Assert.Equal(1, _client.RequestCount);

        _client.Permission = NotificationPermission.Allowed;
        _client.PendingRequest.SetResult(true);
        await first;

        Assert.Single(_client.Sent);
        Assert.False(notifications.IsBusy);
    }

    [Theory]
    [InlineData(NotificationAuthorization.Authorized, true, "Windows notifications allowed")]
    [InlineData(NotificationAuthorization.Authorized, false, "Permission granted · banners disabled")]
    [InlineData(NotificationAuthorization.Denied, false, "Blocked in Windows settings")]
    [InlineData(NotificationAuthorization.NotDetermined, false, "Permission not requested")]
    public async Task ThePermissionLineNamesTheState(
        NotificationAuthorization authorization,
        bool alertsEnabled,
        string text)
    {
        _client.Permission = new NotificationPermission(authorization, alertsEnabled);
        using var notifications = Service();
        Assert.Equal("Checking permission", notifications.PermissionText);
        Assert.False(notifications.ShowsRequestButton);

        await notifications.RefreshAuthorizationAsync();

        Assert.Equal(text, notifications.PermissionText);
        Assert.Equal(
            authorization == NotificationAuthorization.NotDetermined,
            notifications.ShowsRequestButton);
    }

    [Fact]
    public void StartingReadsThePermissionWithoutAskingOrSending()
    {
        using var notifications = Service();

        notifications.Start();

        Assert.True(notifications.AuthorizationChecked);
        Assert.Equal(1, _client.PermissionReads);
        Assert.Equal(0, _client.RequestCount);
        Assert.Empty(_client.Sent);
    }

    [Fact]
    public async Task AnUnreadablePermissionCountsAsUnknown()
    {
        _client.PermissionError = new InvalidOperationException("private detail");
        using var notifications = Service();

        await notifications.RefreshAuthorizationAsync();

        Assert.Equal(NotificationAuthorization.NotDetermined, notifications.Authorization);
        Assert.True(notifications.AuthorizationChecked);
    }

    [Fact]
    public async Task ShownTextsFollowALaterLanguageChange()
    {
        using var notifications = Service();
        await notifications.SendTestAsync();
        var notified = false;
        notifications.PropertyChanged += (_, _) => notified = true;

        _settings.Language = AppLanguage.Korean;

        Assert.True(notified);
        Assert.Equal("테스트 알림을 Windows에 전달했습니다.", notifications.TestMessage);
        Assert.Equal("Windows 알림 허용됨", notifications.PermissionText);
    }

    [Fact]
    public void TurningAnAlertOnAsksForPermissionAndTurningItOffDoesNot()
    {
        using var notifications = Service();

        _settings.UsageAlertsEnabled = true;
        Assert.Equal(1, _client.RequestCount);
        Assert.True(notifications.AuthorizationChecked);

        var reads = _client.PermissionReads;
        _settings.UsageAlertsEnabled = false;
        Assert.Equal(reads, _client.PermissionReads);
    }

    [Fact]
    public void AnAlertStaysOnWhenPermissionIsRefused()
    {
        _client.GrantsPermission = false;
        using var notifications = Service();

        _settings.ResetAlertsEnabled = true;

        Assert.True(_settings.ResetAlertsEnabled);
        Assert.Equal(NotificationAuthorization.Denied, notifications.Authorization);
    }

    [Fact]
    public void AFailureToOpenWindowsSettingsIsShown()
    {
        using var notifications = Service();
        notifications.OpenSystemSettings();
        Assert.Equal(1, _client.SettingsOpened);
        Assert.Null(notifications.ErrorMessage);

        _client.SettingsError = new NotificationClientException("Settings", "0x80070002");
        notifications.OpenSystemSettings();

        Assert.Contains("(Settings 0x80070002)", notifications.ErrorMessage, StringComparison.Ordinal);
    }

    private UsageNotificationService Service() => new(_settings, _client, store: null);
}
