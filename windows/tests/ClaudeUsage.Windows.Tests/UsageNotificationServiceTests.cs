using System.IO;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Notifications;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageNotificationServiceTests : IDisposable
{
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private readonly TemporaryFolder _folder = new();
    private readonly FakeNotificationClient _client = FakeNotificationClient.Allowed();
    private readonly ManualTimeProvider _clock = new(Start);
    private readonly AppSettings _settings = new()
    {
        Language = AppLanguage.English,
        UsageAlertsEnabled = true,
        ResetAlertsEnabled = true,
        ConnectionAlertsEnabled = true,
    };

    private string StatePath => _folder.PathOf("notification-state.json");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task SeveralCrossedLimitsBecomeOneBanner()
    {
        using var alerts = Service();

        await alerts.LoadedAsync(UsageProvider.Codex, [Metric("five_hour", "5-hour", 72), Metric("seven_day", "7-day", 90.6)]);

        var banner = Assert.Single(_client.Sent);
        Assert.Equal("Codex", banner.Title);
        Assert.Equal("5-hour usage is at 72%.\n7-day usage is at 91%.", banner.Body);
        Assert.Equal("usage-codex", banner.Group);
        Assert.StartsWith("usage-codex-", banner.Id, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABannerHoldsAtMostFourLines()
    {
        using var alerts = Service();

        await alerts.LoadedAsync(
            UsageProvider.Claude,
            [.. Enumerable.Range(1, 5).Select(index => Metric($"limit_{index}", $"Limit {index}", 95))]);

        var lines = Assert.Single(_client.Sent).Body.Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.Equal("Limit 4 usage is at 95%.", lines[^1]);
    }

    [Fact]
    public async Task EveryKindOfAlertHasItsOwnWording()
    {
        _settings.Language = AppLanguage.Korean;
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5시간", 95, Start.AddMinutes(1))]);
        _clock.Advance(TimeSpan.FromMinutes(2));
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5시간", 1, Start.AddHours(5))]);
        await alerts.FailedAsync(UsageProvider.Claude, loginRequired: true);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await alerts.FailedAsync(UsageProvider.Codex, loginRequired: false);
        }

        Assert.Equal(
            [
                "5시간 사용량이 95%입니다.",
                "5시간 사용량이 초기화되었습니다.",
                "로그인 세션이 만료되었습니다. ClaudeUsage에서 연결 상태를 확인해 주세요.",
                "사용량 조회가 연속 3회 실패했습니다. 표시된 값은 최신 정보가 아닐 수 있습니다.",
            ],
            _client.Sent.Select(banner => banner.Body));
        Assert.Equal(["Claude", "Claude", "Claude", "Codex"], _client.Sent.Select(banner => banner.Title));
    }

    [Fact]
    public async Task ARestartDoesNotRepeatAnAlert()
    {
        using (var beforeRestart = Service())
        {
            await beforeRestart.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 80)]);
        }

        using var afterRestart = Service();
        await afterRestart.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 80)]);
        Assert.Single(_client.Sent);

        await afterRestart.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 92)]);
        Assert.Equal(2, _client.Sent.Count);
    }

    [Fact]
    public async Task AFailedDeliveryIsTriedAgainOnTheNextRefresh()
    {
        _client.DeliveryError = new NotificationClientException("Toast", "0x803E0111");
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 92)]);
        Assert.Contains("(Toast 0x803E0111)", alerts.ErrorMessage, StringComparison.Ordinal);

        _client.DeliveryError = null;
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 92)]);

        Assert.Single(_client.Sent);
        Assert.Null(alerts.ErrorMessage);
    }

    [Fact]
    public async Task AnUnexpectedClientErrorNeverReachesTheRefresh()
    {
        _client.DeliveryError = new InvalidOperationException("private detail");
        using var alerts = Service();

        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 92)]);

        Assert.Contains("InvalidOperationException", alerts.ErrorMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("private detail", alerts.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHiddenServiceIsNeverAlertedOn()
    {
        _settings.CodexVisible = false;
        using var alerts = Service();

        await alerts.LoadedAsync(UsageProvider.Codex, [Metric("five_hour", "5-hour", 95)]);
        await alerts.FailedAsync(UsageProvider.Codex, loginRequired: true);

        Assert.Empty(_client.Sent);
        Assert.False(File.Exists(StatePath));
    }

    [Fact]
    public async Task HidingAServiceForgetsItsCountersOnly()
    {
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);
        await alerts.LoadedAsync(UsageProvider.Codex, [Metric("five_hour", "5-hour", 95)]);

        _settings.CodexVisible = false;
        alerts.ForgetHiddenProviders();

        Assert.Equal(["claude/five_hour"], new NotificationStateStore(StatePath).Load().Counters.Keys);
    }

    [Fact]
    public async Task SigningOutForgetsTheServiceSoTheNextAccountIsAlertedAgain()
    {
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);

        alerts.Forget(UsageProvider.Claude);
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);

        Assert.Equal(2, _client.Sent.Count);
    }

    [Fact]
    public async Task NothingHappensWhileEveryAlertIsOff()
    {
        _settings.UsageAlertsEnabled = false;
        _settings.ResetAlertsEnabled = false;
        _settings.ConnectionAlertsEnabled = false;
        using var alerts = Service();

        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);
        await alerts.FailedAsync(UsageProvider.Claude, loginRequired: true);

        Assert.Equal(0, _client.PermissionReads);
        Assert.Empty(_client.Sent);
        Assert.False(File.Exists(StatePath));
    }

    [Fact]
    public async Task FailuresAreNotCountedWhileConnectionAlertsAreOff()
    {
        _settings.ConnectionAlertsEnabled = false;
        using var alerts = Service();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await alerts.FailedAsync(UsageProvider.Claude, loginRequired: false);
        }

        _settings.ConnectionAlertsEnabled = true;
        await alerts.FailedAsync(UsageProvider.Claude, loginRequired: false);

        Assert.Empty(_client.Sent);
    }

    [Fact]
    public async Task ConnectionAlertsAloneStillFollowTheReadings()
    {
        _settings.UsageAlertsEnabled = false;
        _settings.ResetAlertsEnabled = false;
        using var alerts = Service();
        await alerts.FailedAsync(UsageProvider.Claude, loginRequired: false);
        await alerts.FailedAsync(UsageProvider.Claude, loginRequired: false);

        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);
        await alerts.FailedAsync(UsageProvider.Claude, loginRequired: false);

        Assert.Empty(_client.Sent);
        Assert.Equal(1, new NotificationStateStore(StatePath).Load().Failures["claude"].Count);
    }

    [Fact]
    public async Task BlockedNotificationsLeaveTheStateUntouched()
    {
        _client.Permission = NotificationPermission.Blocked;
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);
        Assert.False(File.Exists(StatePath));

        _client.Permission = NotificationPermission.Allowed;
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);

        Assert.Single(_client.Sent);
    }

    [Fact]
    public async Task ALanguageChangeDoesNotRepeatAnAlert()
    {
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 80)]);

        _settings.Language = AppLanguage.Korean;
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5시간", 80)]);

        Assert.Single(_client.Sent);
    }

    [Fact]
    public async Task AResetIsAnnouncedFromTheClockOfTheApp()
    {
        using var alerts = Service();
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 50, Start.AddMinutes(1))]);
        _clock.Advance(TimeSpan.FromHours(3));

        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 1, Start.AddHours(8))]);

        Assert.Empty(_client.Sent);
    }

    [Fact]
    public async Task WithoutAStoreTheStateStaysInMemory()
    {
        using var alerts = new UsageNotificationService(_settings, _client, store: null, _clock);

        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);
        await alerts.LoadedAsync(UsageProvider.Claude, [Metric("five_hour", "5-hour", 95)]);

        Assert.Single(_client.Sent);
        Assert.Empty(Directory.GetFiles(_folder.FullName));
    }

    private UsageNotificationService Service() =>
        new(_settings, _client, new NotificationStateStore(StatePath), _clock);

    private static UsageDisplayMetric Metric(
        string id,
        string title,
        double utilization,
        DateTimeOffset? reset = null) =>
        new(id, title, utilization, reset, IsWeekly: false);
}
