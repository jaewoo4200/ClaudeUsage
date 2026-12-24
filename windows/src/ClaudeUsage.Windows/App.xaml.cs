using System.Windows;
using ClaudeUsage.Windows.Composition;
using ClaudeUsage.Windows.Diagnostics;
using ClaudeUsage.Windows.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace ClaudeUsage.Windows;

/// <summary>Allows one running app per user, and hands everything else to <see cref="AppHost"/>.</summary>
public partial class App : System.Windows.Application
{
    private readonly StartupRegistrationService _startupRegistration = new();
    private SingleInstanceCoordinator? _singleInstance;
    private AppHost? _host;
    private int _pendingActivation;
    private bool _isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = LaunchOptions.Parse(e.Args);
        var settings = options.IsDiagnostic ? options.CreateDiagnosticSettings() : SettingsStore.Load();
        if (!options.IsDiagnostic && !TryBecomePrimary(settings))
        {
            Shutdown();
            return;
        }

        _host = new AppHost(settings, options, _startupRegistration, EndProcess);
        _host.Start();
        if (Interlocked.Exchange(ref _pendingActivation, 0) != 0)
        {
            _host.ShowFlyout();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _isExiting = true;
        _singleInstance?.Dispose();
        _host?.Dispose();
        base.OnExit(e);
    }

    private bool TryBecomePrimary(AppSettings settings)
    {
        StartupSetting.SynchronizeBeforeHandoff(settings, _startupRegistration);
        var start = SingleInstanceCoordinator.Start(OnActivationRequested);
        _singleInstance = start.Coordinator;
        if (!start.IsPrimary && !start.ActivationForwarded)
        {
            WpfMessageBox.Show(
                L10n.T("app_already_running", settings.Language),
                "ClaudeUsage",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        return start.IsPrimary;
    }

    private void EndProcess(int exitCode)
    {
        _isExiting = true;
        Shutdown(exitCode);
    }

    /// <summary>
    /// Runs when the app was started a second time. The answer is sent only after the UI thread
    /// accepted, so the second process does not rely on a first one that is closing.
    /// </summary>
    private bool OnActivationRequested()
    {
        if (!CanActivate)
        {
            return false;
        }

        try
        {
            return Dispatcher.Invoke(Activate);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or OperationCanceledException)
        {
            return false;
        }
    }

    private bool CanActivate =>
        !_isExiting && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished;

    private bool Activate()
    {
        if (!CanActivate)
        {
            return false;
        }

        if (_host is null)
        {
            Interlocked.Exchange(ref _pendingActivation, 1);
        }
        else
        {
            _host.ShowFlyout();
        }

        return true;
    }
}
