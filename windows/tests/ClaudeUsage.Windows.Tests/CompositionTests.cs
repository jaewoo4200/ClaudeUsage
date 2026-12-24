using System.IO;
using ClaudeUsage.Windows.Composition;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class CompositionTests
{
    [Fact]
    public void TheDayChangeIsAnnouncedOnceAtLocalMidnight()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 7, 13, 23, 59, 0, TimeSpan.FromHours(9)));
        using var clock = new CountdownClock(time);
        var announcements = 0;
        using var notifier = new DayChangeNotifier(clock, () => announcements++, time);

        time.Advance(TimeSpan.FromSeconds(59));
        var beforeMidnight = announcements;
        time.Advance(TimeSpan.FromSeconds(1));
        var atMidnight = announcements;
        time.Advance(TimeSpan.FromHours(23));

        Assert.Equal((0, 1, 1), (beforeMidnight, atMidnight, announcements));
        Assert.Equal(new DateTimeOffset(2026, 7, 15, 0, 0, 0, TimeSpan.FromHours(9)), clock.NextTick);
    }

    [Fact]
    public void ASkippedMidnightCountsAsTheFirstMomentAfterIt()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 7, 13, 23, 0, 0, TimeSpan.Zero))
        {
            Zone = ZoneThatSkipsMidnightOn(new DateTime(2026, 7, 14)),
        };
        using var clock = new CountdownClock(time);

        using var notifier = new DayChangeNotifier(clock, static () => { }, time);

        Assert.Equal(new DateTimeOffset(2026, 7, 14, 0, 0, 0, TimeSpan.Zero), clock.NextTick);
    }

    [Fact]
    public void TheDayFollowsATimeZoneThatChangesWhileTheAppRuns()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 7, 13, 12, 0, 0, TimeSpan.Zero));
        using var clock = new CountdownClock(time);
        var announcements = 0;
        using var notifier = new DayChangeNotifier(clock, () => announcements++, time);

        time.Zone = TimeZoneInfo.CreateCustomTimeZone("Test/East", TimeSpan.FromHours(13), "East", "East");
        clock.FollowSystemClock();

        Assert.Equal(1, announcements);
        Assert.Equal(new DateTimeOffset(2026, 7, 15, 0, 0, 0, TimeSpan.FromHours(13)), clock.NextTick);
    }

    [Fact]
    public void AChangedSystemClockAlsoRenewsTheKnownTimeZone()
    {
        using var clock = new CountdownClock(TimeProvider.System);
        var before = TimeZoneInfo.Local;

        clock.FollowSystemClock();

        Assert.NotSame(before, TimeZoneInfo.Local);
    }

    [Theory]
    [InlineData("http://example.com/")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-settings:startupapps")]
    public void OnlyHttpsPagesAreHandedToWindows(string address) =>
        Assert.Throws<ArgumentException>(() => WebPages.TryOpen(new Uri(address)));

    [Fact]
    public void DiagnosticFilesLiveInTheirOwnFolderAndDisappear()
    {
        string path;
        using (var storage = AppStorage.Temporary())
        {
            var history = storage.History();
            path = history.FilePath;
            history.Record(new(claudeFiveHour: 10), force: true);
            Assert.True(File.Exists(path));
        }

        Assert.StartsWith(Path.GetTempPath(), path, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
    }

    [Fact]
    public void TurningStartupOnRegistersTheApp() => WpfTestHost.Run(() =>
    {
        var backend = new StartupBackend();
        var settings = new AppSettings();
        using var autoSave = new SettingsAutoSave(settings, _ => true);
        using var startup = CreateStartup(settings, autoSave, backend);

        settings.StartWithWindows = true;

        Assert.True(backend.IsEnabled());
    });

    [Fact]
    public void ARefusedRegistrationAtStartTakesTheSettingBackSilently() => WpfTestHost.Run(() =>
    {
        var backend = new StartupBackend { Refuses = true };
        var settings = new AppSettings { StartWithWindows = true };
        using var autoSave = new SettingsAutoSave(settings, _ => true);
        using var startup = CreateStartup(settings, autoSave, backend);

        startup.SynchronizeAtStart();

        Assert.False(settings.StartWithWindows);
        Assert.Equal(1, backend.Attempts);
    });

    [Fact]
    public void DefaultsThatStandInForAnUnreadFileDoNotTouchTheRegistration() => WpfTestHost.Run(() =>
    {
        var portable = new StartupBackend();
        var packaged = new StartupBackend();
        var settings = new AppSettings { StandsInForUnreadFile = true };
        using var autoSave = new SettingsAutoSave(settings, _ => false);
        using var startup = CreateStartup(settings, autoSave, portable);

        startup.SynchronizeAtStart();
        StartupSetting.SynchronizeBeforeHandoff(
            settings,
            new StartupRegistrationService(hasPackageIdentity: true, packaged, portable));

        Assert.Equal((0, 0), (portable.Attempts, packaged.Attempts));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APackageTakesOverTheRegistrationBeforeItHandsOver(bool refuses)
    {
        var portable = new StartupBackend();
        portable.SetEnabled(true);
        var packaged = new StartupBackend { Refuses = refuses };

        StartupSetting.SynchronizeBeforeHandoff(
            new AppSettings { StartWithWindows = true },
            new StartupRegistrationService(hasPackageIdentity: true, packaged, portable));

        Assert.Equal((!refuses, refuses), (packaged.IsEnabled(), portable.IsEnabled()));
    }

    private static StartupSetting CreateStartup(
        AppSettings settings,
        SettingsAutoSave autoSave,
        IStartupRegistrationBackend backend) => new(
            settings,
            autoSave,
            new StartupRegistrationService(hasPackageIdentity: false, new StartupBackend(), backend),
            new AppDialogs(static () => throw new InvalidOperationException("No dialog was expected.")));

    private static TimeZoneInfo ZoneThatSkipsMidnightOn(DateTime day)
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31),
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(DateTime.MinValue, day.Month, day.Day),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(DateTime.MinValue.AddHours(3), 12, 1));
        return TimeZoneInfo.CreateCustomTimeZone("Test/Skip", TimeSpan.Zero, "Skip", "Skip", "Skip", [rule]);
    }

    private sealed class StartupBackend : IStartupRegistrationBackend
    {
        private bool _isEnabled;

        public bool Refuses { get; init; }

        public int Attempts { get; private set; }

        public bool IsEnabled() => _isEnabled;

        public void SetEnabled(bool enabled)
        {
            Attempts++;
            if (Refuses)
            {
                throw new UnauthorizedAccessException();
            }

            _isEnabled = enabled;
        }
    }
}
