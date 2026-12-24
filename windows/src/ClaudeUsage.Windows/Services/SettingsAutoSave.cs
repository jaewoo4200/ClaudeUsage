using System.ComponentModel;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Saves <see cref="AppSettings"/> shortly after any of them changed, so no surface has to. Several
/// changes made at once are written once. Create and use it on the UI thread.
/// </summary>
public sealed class SettingsAutoSave : INotifyPropertyChanged, IDisposable
{
    /// <summary>These follow from other settings and are not stored.</summary>
    private static readonly HashSet<string> DerivedSettings = new(StringComparer.Ordinal)
    {
        nameof(AppSettings.VisibleProviders),
        nameof(AppSettings.OnlyVisibleProvider),
        nameof(AppSettings.UsesSeparateWindows),
    };

    private readonly AppSettings _settings;
    private readonly Func<AppSettings, bool> _save;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private DispatcherOperation? _pending;
    private bool _hasError;
    private bool _isDisposed;

    /// <param name="settings">The settings to follow.</param>
    /// <param name="save">Returns false when nothing was written. Defaults to the settings file.</param>
    public SettingsAutoSave(AppSettings settings, Func<AppSettings, bool>? save = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _save = save ?? SettingsStore.Save;
        _settings.PropertyChanged += OnSettingChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>True while the last attempt to save failed. The values still apply to this run.</summary>
    public bool HasError
    {
        get => _hasError;
        private set
        {
            if (_hasError != value)
            {
                _hasError = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasError)));
            }
        }
    }

    /// <summary>
    /// Saves now. Needed only for widget positions, which change without a notification, and
    /// where the caller has to know whether the settings reached the disk.
    /// </summary>
    public bool SaveNow()
    {
        _pending?.Abort();
        _pending = null;
        HasError = !_save(_settings);
        return !HasError;
    }

    /// <summary>Writes a change that is still waiting, then stops following the settings.</summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _settings.PropertyChanged -= OnSettingChanged;
        if (_pending is not null)
        {
            SaveNow();
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && DerivedSettings.Contains(name))
        {
            return;
        }

        _pending ??= _dispatcher.BeginInvoke(
            () =>
            {
                _pending = null;
                SaveNow();
            },
            DispatcherPriority.Background);
    }
}
