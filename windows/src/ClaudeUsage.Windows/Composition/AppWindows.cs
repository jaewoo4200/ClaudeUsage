using System.Windows;
using System.Windows.Data;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Diagnostics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using WpfBinding = System.Windows.Data.Binding;

namespace ClaudeUsage.Windows.Composition;

/// <summary>Creates the windows and the tray icon, and keeps one of each. UI thread only.</summary>
internal sealed class AppWindows
{
    private readonly AppServices _services;
    private readonly SurfaceContext _context;
    private readonly GeminiConnectionPresenter _geminiConnection;
    private TrayIconService? _tray;
    private SettingsWindow? _settings;
    private UsageHistoryDashboardWindow? _history;

    public AppWindows(AppServices services, IAppActions actions, LaunchMode mode)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _context = new SurfaceContext(
            services.Store,
            actions,
            services.Gemini,
            services.Companion,
            services.AutoSave);
        _geminiConnection = services.BrowserSessions.CreateGeminiConnection(services.Gemini);
        Flyout = new FlyoutWindow(_context);
        if (mode is LaunchMode.FlyoutScreenshot or LaunchMode.RuntimeSmoke)
        {
            // Automated checks have to find it as a normal window that stays open.
            Flyout.ShowInTaskbar = true;
            Flyout.ForceKeepOpenForDiagnostics = true;
        }

        Widgets = new WidgetWindowHost(_context, mode switch
        {
            LaunchMode.Normal => WidgetWindowMode.Normal,
            LaunchMode.WidgetScreenshot => WidgetWindowMode.Standalone,
            _ => WidgetWindowMode.Diagnostic,
        });
    }

    public FlyoutWindow Flyout { get; }

    public WidgetWindowHost Widgets { get; }

    public SettingsWindow? Settings => _settings;

    public UsageHistoryDashboardWindow? History => _history;

    /// <summary>The window a question belongs to: the one the user is working in.</summary>
    public static Window? FindActive() => System.Windows.Application.Current?.Windows
        .OfType<Window>()
        .FirstOrDefault(window => window is { IsActive: true, IsVisible: true });

    public void ShowTrayIcon() => _tray ??= new TrayIconService(_context);

    public void ShowGeminiConnection() => _geminiConnection.Show();

    /// <summary>Shows the windows of a screenshot mode without letting anybody see them.</summary>
    public IReadOnlyList<Window> ShowConcealed(LaunchMode mode)
    {
        IReadOnlyList<Window> windows = mode switch
        {
            LaunchMode.WidgetScreenshot => Widgets.CreateWanted(),
            LaunchMode.SettingsScreenshot => [CreateSettings()],
            LaunchMode.HistoryScreenshot => [CreateHistory()],
            _ => [Flyout],
        };
        foreach (var window in windows)
        {
            ScreenshotWriter.Conceal(window);
            window.Show();
        }

        return windows;
    }

    public void ShowSettings()
    {
        if (_settings is { } open)
        {
            WindowActivationPolicy.RestoreAndActivate(open);
            return;
        }

        var window = CreateSettings();
        window.Show();
        window.Activate();
    }

    public void ShowHistory()
    {
        if (_history is { } open)
        {
            open.ViewModel.Refresh();
            WindowActivationPolicy.RestoreAndActivate(open);
            return;
        }

        var window = CreateHistory();
        window.Show();
        window.Activate();
    }

    public Task CloseGeminiConnectionAsync() => _geminiConnection.CloseAsync();

    public void Close()
    {
        _tray?.Dispose();
        _settings?.Close();
        _history?.Close();
        Widgets.CloseForExit();
        Flyout.CloseForExit();
    }

    private SettingsWindow CreateSettings()
    {
        var window = new SettingsWindow(_context, new SettingsWindowServices(
            _services.History,
            _services.Notifications,
            _services.Updates));
        window.Closed += (_, _) => _settings = null;
        _settings = window;
        return window;
    }

    private UsageHistoryDashboardWindow CreateHistory()
    {
        var viewModel = new UsageHistoryDashboardViewModel(
            _services.History,
            _services.Store,
            _services.Settings);
        var window = new UsageHistoryDashboardWindow(viewModel, _context.Actions.ClearHistory);
        window.CostSection.Content = CreateCostSection(viewModel);
        window.Closed += (_, _) =>
        {
            _history = null;
            viewModel.Dispose();
        };
        _history = window;
        return window;
    }

    private TodayTokenCostSection CreateCostSection(UsageHistoryDashboardViewModel viewModel)
    {
        var section = new TodayTokenCostSection { Store = _services.Store, Actions = _context.Actions };
        section.SetBinding(
            TodayTokenCostSection.IncludesClaudeProperty,
            new WpfBinding(nameof(viewModel.CostIncludesClaude))
            {
                Source = viewModel,
                Mode = BindingMode.OneWay,
            });
        section.SetBinding(
            TodayTokenCostSection.IncludesCodexProperty,
            new WpfBinding(nameof(viewModel.CostIncludesCodex))
            {
                Source = viewModel,
                Mode = BindingMode.OneWay,
            });
        return section;
    }
}
