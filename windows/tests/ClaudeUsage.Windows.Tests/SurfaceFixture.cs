using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Diagnostics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// What a surface gets from the app, with invented readings and nothing that leaves the test:
/// settings are "saved" in memory and actions are only recorded. Create it on the UI thread of the
/// test (<c>WpfTestHost</c>).
/// </summary>
internal sealed class SurfaceFixture : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    /// <param name="settings">Defaults to English settings.</param>
    /// <param name="time">Defaults to the system clock.</param>
    /// <param name="hasReadings">False leaves every service in its first state.</param>
    public SurfaceFixture(AppSettings? settings = null, TimeProvider? time = null, bool hasReadings = true)
    {
        Settings = settings ?? new AppSettings { Language = AppLanguage.English };
        Store = new UsageStore(Settings, time);
        if (hasReadings)
        {
            VisualTestData.Fill(Store);
        }

        History = new UsageHistoryStore(_folder.PathOf("usage-history.json"));
        Companion = new CompanionViewModel(Store, () => Trend);
        AutoSave = new SettingsAutoSave(Settings, _ =>
        {
            Saves++;
            return CanSave;
        });
        Context = new SurfaceContext(Store, Actions, Gemini, Companion, AutoSave);
        Notifications = new UsageNotificationService(Settings, new SilentUsageNotificationClient(), store: null);
        Updates = new UpdateChecker(Settings, new UpdateCheckerServices(
            new EmptyReleaseFeed(),
            new RefusingUpdatePrompt(),
            Actions.OpenWebPage,
            static () => { }));
    }

    public AppSettings Settings { get; }

    public UsageStore Store { get; }

    public UsageHistoryStore History { get; }

    public CompanionViewModel Companion { get; }

    public SettingsAutoSave AutoSave { get; }

    public SurfaceContext Context { get; }

    public UsageNotificationService Notifications { get; }

    public UpdateChecker Updates { get; }

    public SettingsWindowServices SettingsServices => new(History, Notifications, Updates);

    public RecordingAppActions Actions { get; } = new();

    public IdleGeminiConnection Gemini { get; } = new();

    public UsageTrend Trend { get; set; } = UsageTrend.Empty;

    /// <summary>How often the settings would have been written.</summary>
    public int Saves { get; private set; }

    public bool CanSave { get; set; } = true;

    public void Dispose()
    {
        Updates.Dispose();
        Notifications.Dispose();
        AutoSave.Dispose();
        Companion.Dispose();
        Store.Dispose();
        _folder.Dispose();
    }
}

/// <summary>A Gemini connection that only shows the texts it was given.</summary>
internal sealed class IdleGeminiConnection : IGeminiConnection
{
    public event EventHandler? Changed;

    public GeminiRecoverySource? RecoverySource { get; set; }

    public string? RecoveryAttemptSummary { get; set; }

    public string? RefreshFailureSummary { get; set; }

    public Task ConnectAsync(
        string cookieHeader,
        int accountIndex,
        GeminiRecoverySource? recoverySource,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public void DisableRecovery() => throw new NotSupportedException();

    public bool Disconnect() => throw new NotSupportedException();

    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

internal sealed class EmptyReleaseFeed : IReleaseFeed
{
    public Task<IReadOnlyList<PublishedRelease>> FetchAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PublishedRelease>>([]);
}

internal sealed class RefusingUpdatePrompt : IUpdatePrompt
{
    public Task<bool> AskAsync(string installedVersion, AvailableUpdate update) => Task.FromResult(false);

    public void Activate()
    {
        // There is no window to bring to the front.
    }
}
