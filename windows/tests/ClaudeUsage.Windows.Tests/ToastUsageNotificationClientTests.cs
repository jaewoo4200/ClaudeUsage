using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using ClaudeUsage.Windows.Services;
using Windows.UI.Notifications;

namespace ClaudeUsage.Windows.Tests;

public sealed class ToastUsageNotificationClientTests
{
    private static readonly UsageNotificationRequest Request = new(
        "usage-codex-" + new string('0', 32),
        "usage-codex",
        "Codex",
        "5시간 사용량이 72%입니다.\n7일 사용량이 90%입니다.");

    private readonly FakeToastPlatform _platform = new();
    private readonly FakeRegistration _registration = new();
    private readonly ManualTimeProvider _clock = new(DateTimeOffset.UnixEpoch);
    private readonly List<string> _openedAddresses = [];
    private int _activations;

    [Theory]
    [InlineData(NotificationSetting.Enabled, NotificationAuthorization.Authorized)]
    [InlineData(NotificationSetting.DisabledForApplication, NotificationAuthorization.Denied)]
    [InlineData(NotificationSetting.DisabledForUser, NotificationAuthorization.Denied)]
    [InlineData(NotificationSetting.DisabledByGroupPolicy, NotificationAuthorization.Denied)]
    [InlineData(NotificationSetting.DisabledByManifest, NotificationAuthorization.Denied)]
    [InlineData((NotificationSetting)99, NotificationAuthorization.NotDetermined)]
    public async Task TheWindowsSwitchBecomesThePermission(
        NotificationSetting setting,
        NotificationAuthorization expected)
    {
        _platform.Setting = () => setting;

        var permission = await Client().GetPermissionAsync();

        Assert.Equal(expected, permission.Authorization);
        Assert.Equal(expected == NotificationAuthorization.Authorized, permission.AlertsEnabled);
    }

    [Fact]
    public async Task AnAppWindowsHasNotSeenYetMayNotify()
    {
        _platform.Setting = () => throw new COMException("not found", unchecked((int)0x80070490));

        Assert.Equal(NotificationPermission.Allowed, await Client().GetPermissionAsync());
    }

    [Fact]
    public async Task ReadingThePermissionNeverRegistersTheApp()
    {
        _ = await Client().GetPermissionAsync();

        Assert.Equal(0, _registration.Calls);
    }

    [Fact]
    public async Task ABrokenNotificationPlatformIsReportedOnlyWhenPermissionIsRequested()
    {
        _platform.Setting = () => throw new COMException("unavailable", unchecked((int)0x803E0105));
        using var service = new UsageNotificationService(
            new AppSettings { Language = AppLanguage.English },
            Client(),
            store: null);

        await service.RefreshAuthorizationAsync();
        Assert.True(service.ShowsRequestButton);
        Assert.Null(service.ErrorMessage);

        Assert.False(await service.RequestAuthorizationAsync());
        Assert.Contains("(Toast 0x803E0105)", service.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestingPermissionRegistersTheAppAndReadsTheSwitchAgain()
    {
        Assert.True(await Client().RequestAuthorizationAsync());
        Assert.Equal(1, _registration.Calls);

        _platform.Setting = () => NotificationSetting.DisabledForUser;
        Assert.False(await Client().RequestAuthorizationAsync());
    }

    [Fact]
    public async Task AToastIsShownAfterTheAppWasRegistered()
    {
        _platform.OnShow = () => Assert.Equal(1, _registration.Calls);

        await SendAsync(Client());

        var message = Assert.Single(_platform.Shown);
        Assert.Equal(Request.Id, message.Tag);
        Assert.Equal(Request.Group, message.Group);
        Assert.Equal(ToastContent.Build(Request.Title, Request.Body), message.Xml);
    }

    [Fact]
    public async Task APackagedBuildNeedsNoRegistration()
    {
        await SendAsync(Client(isPackaged: true));

        Assert.Single(_platform.Shown);
        Assert.Equal(0, _registration.Calls);
    }

    [Fact]
    public async Task ASubmittedToastWaitsHalfASecondForARejection()
    {
        var send = Client().SendAsync(Request);
        await WaitUntilAsync(() => _platform.Shown.Count == 1);
        await Task.Delay(50);
        Assert.False(send.IsCompleted);

        await CompleteAsync(send);
    }

    [Fact]
    public async Task ARejectedToastIsAFailureWithItsCode()
    {
        _platform.FailsWith = unchecked((int)0x803E0111);

        var failure = await Assert.ThrowsAsync<NotificationClientException>(
            () => Client().SendAsync(Request));

        Assert.Equal("Toast", failure.Domain);
        Assert.Equal("0x803E0111", failure.Code);
    }

    [Fact]
    public async Task AnErrorWhileShowingIsAFailureWithItsCode()
    {
        _platform.OnShow = () => throw new COMException("private detail", unchecked((int)0x80070005));

        var failure = await Assert.ThrowsAsync<NotificationClientException>(
            () => Client().SendAsync(Request));

        Assert.Equal("Toast 0x80070005", failure.Message);
    }

    [Fact]
    public async Task NothingIsShownWhenTheAppCannotBeRegistered()
    {
        _registration.Error = new UnauthorizedAccessException("private detail");

        var failure = await Assert.ThrowsAsync<NotificationClientException>(
            () => Client().SendAsync(Request));

        Assert.Equal("Toast 0x80070005", failure.Message);
        Assert.Empty(_platform.Shown);
    }

    [Fact]
    public async Task AClickIsPostedToTheThreadThatSentTheToast()
    {
        var context = new RecordingContext();
        var previous = SynchronizationContext.Current;
        Task send;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            send = Client().SendAsync(Request);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        await CompleteAsync(send);
        context.PostedByClick.Clear();
        _platform.Click();

        Assert.Equal(0, _activations);
        Assert.Single(context.PostedByClick)();
        Assert.Equal(1, _activations);
    }

    [Fact]
    public void TheSettingsButtonOpensTheNotificationPage()
    {
        Client().OpenSystemSettings();

        Assert.Equal(["ms-settings:notifications"], _openedAddresses);
    }

    [Fact]
    public void AFailureToOpenSettingsNamesItsCode()
    {
        var client = new ToastUsageNotificationClient(
            _platform,
            _registration,
            () => { },
            _ => throw new Win32Exception(2));

        var failure = Assert.Throws<NotificationClientException>(client.OpenSystemSettings);

        Assert.Equal("Settings", failure.Domain);
    }

    [Fact]
    public void ToastTextIsDataAndTheToastIsSilent()
    {
        var toast = XElement.Parse(ToastContent.Build(
            "Codex",
            "</text><action/> & \"GPT\" · 5시간 \u0001\ud800\n7일"));

        Assert.Equal("toast", toast.Name.LocalName);
        Assert.Equal(["visual", "audio"], toast.Elements().Select(element => element.Name.LocalName));
        Assert.Equal("true", (string?)toast.Element("audio")?.Attribute("silent"));
        var binding = toast.Element("visual")?.Element("binding");
        Assert.Equal("ToastGeneric", (string?)binding?.Attribute("template"));
        Assert.Equal(
            ["Codex", "</text><action/> & \"GPT\" · 5시간 \ufffd\n7일"],
            binding?.Elements("text").Select(element => element.Value));
        Assert.Empty(toast.Descendants("action"));
    }

    [Fact]
    public void ToastIdsFitTheLimitsOfWindows()
    {
        const int maximumTagLength = 64;

        Assert.True($"notification-test-{Guid.NewGuid():N}".Length <= maximumTagLength);
        Assert.True($"usage-gemini-{Guid.NewGuid():N}".Length <= maximumTagLength);
    }

    [Fact]
    public void ThePortableBuildRegistersItsNameAndACopyOfItsIconOnce()
    {
        using var folder = new TemporaryFolder();
        var store = new FakeAppUserModelIdStore();
        var iconPath = folder.PathOf(Path.Combine("data", "icon.png"));
        var registration = new PortableToastAppRegistration(store, iconPath, AppIconImage.ToPng);

        registration.EnsureRegistered();
        registration.EnsureRegistered();

        Assert.Equal([("ClaudeUsage.Windows", "ClaudeUsage", iconPath)], store.Written);
        using var icon = new System.Drawing.Bitmap(iconPath);
        Assert.Equal(new System.Drawing.Size(256, 256), icon.Size);
    }

    [Fact]
    public void ARefusedRegistrationIsTriedAgain()
    {
        using var folder = new TemporaryFolder();
        var store = new FakeAppUserModelIdStore { Error = new UnauthorizedAccessException() };
        var registration = new PortableToastAppRegistration(store, folder.PathOf("icon.png"), () => [1]);
        Assert.Throws<UnauthorizedAccessException>(registration.EnsureRegistered);

        store.Error = null;
        registration.EnsureRegistered();

        Assert.Single(store.Written);
    }

    [Fact]
    public void AnIconThatCannotBeSavedDoesNotStopTheRegistration()
    {
        using var folder = new TemporaryFolder();
        var blockedPath = folder.PathOf("icon.png");
        Directory.CreateDirectory(blockedPath);
        var store = new FakeAppUserModelIdStore();

        new PortableToastAppRegistration(store, blockedPath, () => [1]).EnsureRegistered();

        Assert.Equal([("ClaudeUsage.Windows", "ClaudeUsage", null)], store.Written);
    }

    private ToastUsageNotificationClient Client(bool isPackaged = false) => new(
        _platform,
        isPackaged ? null : _registration,
        () => _activations++,
        _openedAddresses.Add,
        _clock);

    private Task SendAsync(ToastUsageNotificationClient client) => CompleteAsync(client.SendAsync(Request));

    /// <summary>Moves the clock until the wait for a rejection is over.</summary>
    private async Task CompleteAsync(Task send)
    {
        await WaitUntilAsync(() =>
        {
            _clock.Advance(TimeSpan.FromMilliseconds(500));
            return send.IsCompleted;
        });
        await send;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 500; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
        }

        Assert.Fail("The expected state was not reached.");
    }

    private sealed class FakeToastPlatform : IToastPlatform
    {
        private Action? _activated;

        public Func<NotificationSetting> Setting { get; set; } = () => NotificationSetting.Enabled;

        public Action? OnShow { get; set; }

        public int? FailsWith { get; set; }

        public List<ToastMessage> Shown { get; } = [];

        public NotificationSetting ReadSetting() => Setting();

        public void Show(ToastMessage message, Action activated, Action<int> failed)
        {
            OnShow?.Invoke();
            _activated = activated;
            Shown.Add(message);
            if (FailsWith is { } result)
            {
                failed(result);
            }
        }

        public void Click() => _activated!();
    }

    private sealed class FakeRegistration : IToastAppRegistration
    {
        public int Calls { get; private set; }

        public Exception? Error { get; set; }

        public void EnsureRegistered()
        {
            Calls++;
            if (Error is { } error)
            {
                throw error;
            }
        }
    }

    private sealed class FakeAppUserModelIdStore : IAppUserModelIdStore
    {
        public List<(string AppUserModelId, string DisplayName, string? IconPath)> Written { get; } = [];

        public Exception? Error { get; set; }

        public void Write(string appUserModelId, string displayName, string? iconPath)
        {
            if (Error is { } error)
            {
                throw error;
            }

            Written.Add((appUserModelId, displayName, iconPath));
        }
    }

    /// <summary>Runs awaited continuations at once and keeps every other post for the test.</summary>
    private sealed class RecordingContext : SynchronizationContext
    {
        public List<Action> PostedByClick { get; } = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            if (state is Action and not null && d.Method.DeclaringType?.FullName?.Contains(
                    nameof(ToastUsageNotificationClient),
                    StringComparison.Ordinal) == true)
            {
                PostedByClick.Add(() => d(state));
                return;
            }

            ThreadPool.QueueUserWorkItem(_ => d(state));
        }
    }
}
