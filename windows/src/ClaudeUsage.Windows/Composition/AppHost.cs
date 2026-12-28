using System.Diagnostics;
using ClaudeUsage.Windows.Diagnostics;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Composition;

/// <summary>Puts the app together, starts it in the chosen mode and takes it apart again.</summary>
internal sealed class AppHost : IDisposable
{
    private readonly LaunchOptions _options;
    private readonly Action<int> _shutdown;
    private readonly AppServices _services;
    private readonly AppWindows _windows;
    private readonly ClaudeSignIn _claudeSignIn;
    private readonly StartupSetting? _startup;
    private bool _isQuitting;

    /// <param name="settings">The saved settings, or the ones a diagnostic mode starts with.</param>
    /// <param name="options">The command line.</param>
    /// <param name="registration">Windows' list of startup apps.</param>
    /// <param name="shutdown">Ends the process with an exit code.</param>
    public AppHost(
        AppSettings settings,
        LaunchOptions options,
        StartupRegistrationService registration,
        Action<int> shutdown)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
        Controls.CompanionControl.ForceMotionForDiagnostics = options.ForcesMotion;
        ThemeResourceManager.Initialize(settings);

        AppActions? actions = null;
        _services = new AppServices(settings, options.IsDiagnostic, new AppServiceCallbacks(
            () => actions?.ShowFlyout(),
            address => actions?.OpenWebPage(address),
            AppWindows.FindActive));
        var dialogs = new AppDialogs(AppWindows.FindActive);
        _claudeSignIn = new ClaudeSignIn(_services, dialogs);
        actions = new AppActions(_services, dialogs, _claudeSignIn, Quit);
        _windows = new AppWindows(_services, actions, options.Mode);
        actions.Attach(_windows);
        if (!options.IsDiagnostic)
        {
            _startup = new StartupSetting(settings, _services.AutoSave, registration, dialogs);
        }
    }

    public void Start()
    {
        if (_options.IsDiagnostic)
        {
            StartDiagnostic();
            return;
        }

        _claudeSignIn.CleanUpStaleProfiles();
        _windows.ShowTrayIcon();
        _startup?.SynchronizeAtStart();
        _windows.Widgets.Start();
        _services.Notifications.Start();
        _services.Updates.Start();
        _ = StartReadingAsync();
        if (!_options.StartsInBackground)
        {
            ShowFlyout();
        }
    }

    public void ShowFlyout() => _windows.Flyout.ShowNearNotificationArea();

    /// <summary>
    /// Ends the app after the sign-in windows removed their browser data. An exit without this,
    /// as when Windows shuts down, leaves that work to the next start.
    /// </summary>
    public async void Quit()
    {
        if (_isQuitting)
        {
            return;
        }

        _isQuitting = true;
        try
        {
            await _claudeSignIn.CloseAsync();
            await _windows.CloseGeminiConnectionAsync();
        }
        catch (Exception exception)
        {
            // The app must end anyway, and the next start removes what is left.
            Debug.WriteLine($"Sign-in clean-up failed: {exception.GetType().Name}");
        }
        finally
        {
            _shutdown(0);
        }
    }

    public void Dispose()
    {
        _startup?.Dispose();
        _claudeSignIn.Abandon();
        _windows.Close();
        _services.Dispose();
        ThemeResourceManager.Shutdown();
    }

    /// <summary>Nothing may read a browser session before the leftovers of an earlier run are gone.</summary>
    private async Task StartReadingAsync()
    {
        try
        {
            await _services.BrowserSessions.CleanUpAsync();
        }
        catch (Exception exception)
        {
            // The next start tries again. Usage can be read either way.
            Debug.WriteLine($"Browser data clean-up failed: {exception.GetType().Name}");
        }

        if (!_isQuitting)
        {
            _services.Refresher.Start();
        }
    }

    private void StartDiagnostic()
    {
        VisualTestData.Fill(_services.Store);
        foreach (var (at, snapshot) in VisualTestData.History(_services.Store.Now))
        {
            _services.History.Record(snapshot, at, force: true);
        }

        _services.Store.NotifyChanged();
        if (_options.ScreenshotPath is { } path)
        {
            _ = ScreenshotWriter.WriteAsync(_windows.ShowConcealed(_options.Mode), path, _shutdown);
            return;
        }

        switch (_options.Mode)
        {
            case LaunchMode.WidgetScreenshot:
                _windows.Widgets.Start();
                break;
            case LaunchMode.SettingsScreenshot:
                _windows.ShowSettings();
                break;
            case LaunchMode.HistoryScreenshot:
                _windows.ShowHistory();
                break;
            case LaunchMode.RuntimeSmoke:
                _windows.Widgets.Start();
                _windows.ShowSettings();
                _windows.ShowHistory();
                ShowFlyout();
                _ = new RuntimeSmokeTest(_windows, _options.RuntimeSmokeResultPath).RunAsync(_shutdown);
                break;
            default:
                ShowFlyout();
                break;
        }
    }
}
