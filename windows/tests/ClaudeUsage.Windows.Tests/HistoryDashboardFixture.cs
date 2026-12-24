using System.IO;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>A history file in a temporary folder with the settings and clock the dashboard reads.</summary>
internal sealed class HistoryDashboardFixture : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("ClaudeUsage-dashboard-");

    public HistoryDashboardFixture(AppLanguage language = AppLanguage.English)
    {
        Settings = new AppSettings
        {
            Language = language,
            Appearance = AppearanceMode.Light,
            UsageHistoryEnabled = true,
        };
        Settings.SetProviderVisible(UsageProvider.Gemini, visible: true);
        Clock = new ManualTimeProvider(UsageSamples.Now);
        Usage = new UsageStore(Settings, Clock);
        Store = new UsageHistoryStore(
            Path.Combine(_directory.FullName, "history.json"),
            new UsageHistoryOptions { RetentionInterval = TimeSpan.FromDays(365 * 100) });
    }

    public AppSettings Settings { get; }

    public ManualTimeProvider Clock { get; }

    public UsageStore Usage { get; }

    public UsageHistoryStore Store { get; }

    public DateTimeOffset Now => Usage.Now;

    public UsageHistoryDashboardViewModel CreateViewModel() => new(Store, Usage, Settings);

    public void Record(double minutesAgo, UsageHistorySnapshot snapshot) =>
        Assert.True(Store.Record(snapshot, Now.AddMinutes(-minutesAgo), force: true));

    /// <summary>The invented readings of the macOS 1.8.0 screenshots: 90 samples, ten minutes apart.</summary>
    public void RecordScreenshotSamples()
    {
        for (var index = 0; index < 90; index++)
        {
            Record(
                (90 - index) * 10,
                new UsageHistorySnapshot(
                    claudeWeekly: 20 + (index / 2d),
                    openAIFiveHour: 15 + (index / 3d),
                    openAIWeekly: 10,
                    geminiFiveHour: 1,
                    geminiWeekly: 2));
        }
    }

    public void Dispose()
    {
        Usage.Dispose();
        _directory.Delete(recursive: true);
    }
}
