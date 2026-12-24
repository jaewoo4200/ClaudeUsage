using System.ComponentModel;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>
/// One card of the settings window. Plain switches bind to <see cref="Settings"/>; a card only adds
/// what follows from several settings. After any change every property of the card is read again.
/// </summary>
public abstract class SettingsCardModel : INotifyPropertyChanged, IDisposable
{
    private static readonly PropertyChangedEventArgs EveryProperty = new(string.Empty);

    protected SettingsCardModel(AppSettings settings)
    {
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        Settings.PropertyChanged += OnSettingChanged;
    }

    /// <summary>Raised without a property name: every property may have changed.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    public AppSettings Settings { get; }

    protected bool IsDisposed { get; private set; }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        Settings.PropertyChanged -= OnSettingChanged;
        Unsubscribe();
        GC.SuppressFinalize(this);
    }

    /// <summary>Ends subscriptions other than the one to the settings.</summary>
    protected virtual void Unsubscribe()
    {
    }

    protected virtual void OnChanged() => PropertyChanged?.Invoke(this, EveryProperty);

    protected string Text(string key) => L10n.T(key, Settings.Language);

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e) => OnChanged();
}
