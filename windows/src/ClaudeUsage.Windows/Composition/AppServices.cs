using System.Net;
using System.Net.Http;
using System.Windows;
using ClaudeUsage.Core.History;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Composition;

/// <summary>What the services ask of the windows.</summary>
/// <param name="ShowFlyout">A click on a notification.</param>
/// <param name="OpenWebPage">Opens a release page in the browser.</param>
/// <param name="FindOwner">The window a question belongs to, or null.</param>
internal sealed record AppServiceCallbacks(
    Action ShowFlyout,
    Action<Uri> OpenWebPage,
    Func<Window?> FindOwner);

/// <summary>
/// Creates everything that reads, stores or reports usage and disposes it in the right order.
/// UI thread only.
/// </summary>
internal sealed class AppServices : IDisposable
{
    private static readonly TimeSpan ClaudeRequestTimeout = TimeSpan.FromSeconds(25);

    private readonly AppStorage _storage;
    private readonly HttpClient _claudeHttp;
    private readonly GeminiUsageService _geminiUsage;
    private readonly DayChangeNotifier _dayChange;

    public AppServices(AppSettings settings, bool isDiagnostic, AppServiceCallbacks callbacks)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(callbacks);
        IsDiagnostic = isDiagnostic;
        _storage = isDiagnostic ? AppStorage.Temporary() : AppStorage.ForUser();
        AutoSave = isDiagnostic ? new SettingsAutoSave(settings, _ => true) : new SettingsAutoSave(settings);
        Store = new UsageStore(settings);
        History = _storage.History();
        Companion = new CompanionViewModel(Store, () => History.TrendFor(settings, Store.Now));
        Notifications = CreateNotifications(settings, isDiagnostic, callbacks);
        Updates = new UpdateChecker(settings, new UpdateCheckerServices(
            new GitHubReleaseFeed(),
            new WindowUpdatePrompt(settings, callbacks.FindOwner),
            callbacks.OpenWebPage,
            () => AutoSave.SaveNow()));

        ClaudeSession = _storage.ClaudeSession();
        _claudeHttp = CreateClaudeHttp();
        Claude = new ClaudeUsageService(_claudeHttp, ClaudeSession);

        BrowserSessions = new BrowserSessionServices(settings);
        _geminiUsage = new GeminiUsageService();
        Gemini = new GeminiUsageController(
            Store,
            new GeminiConnectionManager(new GeminiConnectionServices(
                _storage.GeminiSession(),
                _storage.GeminiRecords(),
                _geminiUsage,
                BrowserSessions.Importer)),
            Notifications);

        Refresher = new UsageRefresher(Store, new UsageRefresherServices(
            Claude,
            new CodexUsageSource(new CodexExecutableLocator(settings), new CodexAppServerClient()),
            Gemini,
            new LocalUsageCollector(new ClaudeLocalTokenUsageService(), new CodexLocalCostService()),
            new UsageHistoryRecorder(History),
            Notifications));
        CompanionAvatar.SharedCodexPetSource = isDiagnostic ? null : new CodexPetStore();
        _dayChange = new DayChangeNotifier(CountdownClock.Shared, Store.NotifyChanged);
    }

    public bool IsDiagnostic { get; }

    public AppSettings Settings => Store.Settings;

    public SettingsAutoSave AutoSave { get; }

    public UsageStore Store { get; }

    public UsageHistoryStore History { get; }

    public CompanionViewModel Companion { get; }

    public UsageNotificationService Notifications { get; }

    public UpdateChecker Updates { get; }

    public IClaudeCookieStore ClaudeSession { get; }

    public ClaudeUsageService Claude { get; }

    public BrowserSessionServices BrowserSessions { get; }

    public GeminiUsageController Gemini { get; }

    public UsageRefresher Refresher { get; }

    public void Dispose()
    {
        Refresher.Dispose();
        _dayChange.Dispose();
        Updates.Dispose();
        Gemini.Dispose();
        _geminiUsage.Dispose();
        _claudeHttp.Dispose();
        Notifications.Dispose();
        Companion.Dispose();
        Store.Dispose();
        AutoSave.Dispose();
        _storage.Dispose();
    }

    private static UsageNotificationService CreateNotifications(
        AppSettings settings,
        bool isDiagnostic,
        AppServiceCallbacks callbacks) =>
        isDiagnostic
            ? new UsageNotificationService(settings, new SilentUsageNotificationClient(), store: null)
            : new UsageNotificationService(
                settings,
                ToastUsageNotificationClient.Create(callbacks.ShowFlyout),
                new NotificationStateStore());

    /// <summary>
    /// A redirect could carry the session to another address, so none is followed, and the only
    /// cookies sent are the ones of the saved session.
    /// </summary>
    private static HttpClient CreateClaudeHttp() => new(
        new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
        },
        disposeHandler: true)
    {
        Timeout = ClaudeRequestTimeout,
    };
}
