using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The states of the "Notifications" card, with a stand-in for Windows.</summary>
public sealed class SettingsNotificationCardTests
{
    [Theory]
    [InlineData(NotificationAuthorization.NotDetermined, true, "notifications_not_requested", true, true)]
    [InlineData(NotificationAuthorization.Authorized, true, "notifications_allowed", false, true)]
    [InlineData(NotificationAuthorization.Authorized, false, "notifications_banners_off", false, true)]
    [InlineData(NotificationAuthorization.Denied, false, "notifications_denied", false, false)]
    public void ThePermissionDecidesWhatTheCardOffers(
        NotificationAuthorization authorization,
        bool alertsEnabled,
        string textKey,
        bool canRequest,
        bool canTest) => Run(
            new FakeNotificationClient { Permission = new NotificationPermission(authorization, alertsEnabled) },
            (_, host) =>
            {
                Assert.Equal(L10n.T(textKey, AppLanguage.English), host.Find<TextBlock>("PermissionText").Text);
                Assert.Equal(canRequest, host.Find<Button>("RequestPermissionButton").IsVisible);
                Assert.Equal(canTest, host.Find<Button>("SendTestButton").IsEnabled);
                Assert.False(host.Find<TextBlock>("NotificationErrorText").IsVisible);
                Assert.False(host.Find<TextBlock>("NotificationTestText").IsVisible);
                Assert.False(host.Find<ConnectionSpinner>("NotificationSpinner").IsVisible);
            });

    [Fact]
    public void ThePermissionIsReadAgainWhenTheUserComesBack()
    {
        var client = new FakeNotificationClient { Permission = NotificationPermission.Blocked };
        Run(client, (_, host) =>
        {
            Assert.False(host.Find<Button>("SendTestButton").IsEnabled);
            var reads = client.PermissionReads;
            Assert.True(reads > 0);

            client.Permission = NotificationPermission.Allowed;
            typeof(Window).GetMethod("OnActivated", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(host.Window, [EventArgs.Empty]);
            host.Settle();

            Assert.True(client.PermissionReads > reads);
            Assert.True(host.Find<Button>("SendTestButton").IsEnabled);
            Assert.Equal(
                L10n.T("notifications_allowed", AppLanguage.English),
                host.Find<TextBlock>("PermissionText").Text);
        });
    }

    [Fact]
    public void AnOpenRequestShowsASpinnerAndLocksTheButtons()
    {
        var pending = new TaskCompletionSource<bool>();
        var client = new FakeNotificationClient { PendingRequest = pending };
        Run(client, (_, host) =>
        {
            host.Press("RequestPermissionButton");
            Assert.True(host.Find<ConnectionSpinner>("NotificationSpinner").IsVisible);
            Assert.False(host.Find<Button>("RequestPermissionButton").IsEnabled);
            Assert.False(host.Find<Button>("SendTestButton").IsEnabled);

            client.Permission = NotificationPermission.Allowed;
            pending.SetResult(true);
            host.Settle();
            Assert.False(host.Find<ConnectionSpinner>("NotificationSpinner").IsVisible);
            Assert.False(host.Find<Button>("RequestPermissionButton").IsVisible);
            Assert.True(host.Find<Button>("SendTestButton").IsEnabled);
        });
    }

    [Fact]
    public void ATestNotificationReportsItsResultInTheCurrentLanguage()
    {
        var client = FakeNotificationClient.Allowed();
        Run(client, (fixture, host) =>
        {
            host.Press("SendTestButton");
            var message = host.Find<TextBlock>("NotificationTestText");
            Assert.Single(client.Sent);
            Assert.True(message.IsVisible);
            Assert.Equal(L10n.T("notifications_test_sent", AppLanguage.English), message.Text);

            fixture.Settings.Language = AppLanguage.Korean;
            host.Settle();
            Assert.Equal(
                L10n.T("notifications_test_sent", AppLanguage.Korean),
                System.Windows.Automation.AutomationProperties.GetName(message));
        });
    }

    [Fact]
    public void AFailedTestShowsTheErrorInTheWarningColour()
    {
        var client = FakeNotificationClient.Allowed();
        client.DeliveryError = new InvalidOperationException("invented failure");
        Run(client, (_, host) =>
        {
            host.Press("SendTestButton");
            var error = host.Find<TextBlock>("NotificationErrorText");
            Assert.True(error.IsVisible);
            Assert.NotEmpty(error.Text);
            Assert.Same(host.Window.FindResource("WarningBrush"), error.Foreground);
            Assert.False(host.Find<TextBlock>("NotificationTestText").IsVisible);
        });
    }

    [Fact]
    public void SwitchingAnAlertOnAsksForPermission()
    {
        var client = new FakeNotificationClient();
        Run(client, (fixture, host) =>
        {
            host.Toggle(host.Find<SettingsSwitch>("ResetAlertsSwitch"));
            host.Settle();
            Assert.True(fixture.Settings.ResetAlertsEnabled);
            Assert.Equal(1, client.RequestCount);
        });
    }

    [Fact]
    public void TheSettingsButtonOpensTheWindowsPage()
    {
        var client = FakeNotificationClient.Allowed();
        Run(client, (_, host) =>
        {
            host.Press("OpenNotificationSettingsButton");
            Assert.Equal(1, client.SettingsOpened);
        });
    }

    [Fact]
    public void ACheckForUpdatesGoesThroughTheAppAndShowsItsResult() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        var feed = new HeldReleaseFeed();
        var prompt = new CountingUpdatePrompt();
        using var updates = new UpdateChecker(
            fixture.Settings,
            new UpdateCheckerServices(feed, prompt, fixture.Actions.OpenWebPage, static () => { }),
            installedVersion: "1.8.2");
        using var host = new SettingsWindowHost(
            fixture, new SettingsWindowServices(fixture.History, fixture.Notifications, updates));
        var status = host.Find<TextBlock>("UpdateStatusText");
        var check = host.Find<Button>("CheckForUpdatesButton");
        var spinner = host.Find<ConnectionSpinner>("UpdateSpinner");
        var available = host.Find<Button>("AvailableUpdateButton");
        Assert.False(status.IsVisible);
        Assert.False(spinner.IsVisible);
        Assert.False(available.IsVisible);

        host.Press("CheckForUpdatesButton");
        Assert.Equal([nameof(IAppActions.CheckForUpdates)], fixture.Actions.Calls);

        var running = updates.CheckAsync(manual: true);
        host.Settle();
        Assert.Equal(L10n.T("updates_checking", AppLanguage.English), status.Text);
        Assert.True(spinner.IsVisible);
        Assert.False(check.IsEnabled);

        feed.Answer.SetResult([new PublishedRelease(
            "windows-v1.9.0",
            "https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.9.0",
            Draft: false,
            Prerelease: false,
            [new PublishedReleaseAsset(WindowsReleaseSelector.PortableAssetName("1.9.0"), 4000)])]);
        host.Settle();
        Assert.True(running.IsCompleted);
        Assert.False(spinner.IsVisible);
        Assert.True(check.IsEnabled);
        var offer = L10n.Format("updates_available", AppLanguage.English, "v1.9.0");
        Assert.Equal(offer, status.Text);
        Assert.True(available.IsVisible);
        Assert.Equal(offer, System.Windows.Automation.AutomationProperties.GetName(available));

        Assert.Equal(1, prompt.Questions);
        host.Press("AvailableUpdateButton");
        Assert.Equal(2, prompt.Questions);
    });

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void TheCardStaysWithinTheMacHeight(AppLanguage language) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Language = language });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        // 305 points on macOS without the optional lines. Its own test allows 560 with them.
        Assert.InRange(host.Window.NotificationCard.ActualHeight, 295, 325);
    });

    private static void Run(FakeNotificationClient client, Action<SurfaceFixture, SettingsWindowHost> body) =>
        WpfTestHost.Run(() =>
        {
            using var fixture = new SurfaceFixture();
            using var notifications = new UsageNotificationService(fixture.Settings, client, store: null);
            using var host = new SettingsWindowHost(
                fixture, new SettingsWindowServices(fixture.History, notifications, fixture.Updates));
            body(fixture, host);
        });

    private sealed class HeldReleaseFeed : IReleaseFeed
    {
        public TaskCompletionSource<IReadOnlyList<PublishedRelease>> Answer { get; } = new();

        public Task<IReadOnlyList<PublishedRelease>> FetchAsync(CancellationToken cancellationToken) => Answer.Task;
    }

    private sealed class CountingUpdatePrompt : IUpdatePrompt
    {
        public int Questions { get; private set; }

        public Task<bool> AskAsync(string installedVersion, AvailableUpdate update)
        {
            Questions++;
            return Task.FromResult(false);
        }

        public void Activate()
        {
            // There is no window to bring to the front.
        }
    }
}
