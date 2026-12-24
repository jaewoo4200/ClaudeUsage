using System.ComponentModel;
using System.Windows.Threading;
using ClaudeUsage.Windows.Services.Tray;
using ClaudeUsage.Windows.ViewModels;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// The tray icons with their tooltip and menu. They follow the readings, the settings and the look
/// of the taskbar.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly UsageStore _store;
    private readonly AppSettings _settings;
    private readonly TrayIconController _controller;
    private readonly Func<TaskbarAppearance> _readAppearance;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private bool _isDisposed;

    public TrayIconService(SurfaceContext context)
        : this(context, new WinFormsTrayIconBackend(), TaskbarAppearance.Read)
    {
    }

    internal TrayIconService(
        SurfaceContext context,
        ITrayIconBackend backend,
        Func<TaskbarAppearance> readAppearance)
    {
        ArgumentNullException.ThrowIfNull(context);
        _store = context.Store;
        _settings = context.Settings;
        _readAppearance = readAppearance ?? throw new ArgumentNullException(nameof(readAppearance));
        _controller = new TrayIconController(backend, context.Actions);
        UpdateMenu();
        UpdateIcons();
        _store.Changed += OnStoreChanged;
        _settings.PropertyChanged += OnSettingChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _store.Changed -= OnStoreChanged;
        _settings.PropertyChanged -= OnSettingChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _controller.Dispose();
    }

    /// <summary>Shows what the store and the taskbar look like now.</summary>
    internal void UpdateIcons() => _controller.Show(TrayLabel.From(_store), _readAppearance());

    private void UpdateMenu() => _controller.ShowMenu(TrayMenu.For(_settings));

    private void OnStoreChanged(object? sender, EventArgs e) => UpdateIcons();

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppSettings.FloatingWidgetVisible)
            or nameof(AppSettings.StartWithWindows)
            or nameof(AppSettings.Language))
        {
            UpdateMenu();
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) => QueueIconUpdate();

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => QueueIconUpdate();

    /// <summary>Windows reports system changes on a thread of its own.</summary>
    private void QueueIconUpdate()
    {
        if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
        {
            _ = _dispatcher.BeginInvoke(UpdateIcons, DispatcherPriority.Background);
        }
    }
}
