using System.ComponentModel;
using System.IO;
using System.Security;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Composition;

/// <summary>
/// Keeps Windows' list of startup apps equal to <see cref="AppSettings.StartWithWindows"/>. When
/// either of the two cannot be written, the setting goes back to what is really in effect.
/// </summary>
internal sealed class StartupSetting : IDisposable
{
    private readonly AppSettings _settings;
    private readonly SettingsAutoSave _autoSave;
    private readonly StartupRegistrationService _registration;
    private readonly AppDialogs _dialogs;
    private bool _isReverting;

    public StartupSetting(
        AppSettings settings,
        SettingsAutoSave autoSave,
        StartupRegistrationService registration,
        AppDialogs dialogs)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _autoSave = autoSave ?? throw new ArgumentNullException(nameof(autoSave));
        _registration = registration ?? throw new ArgumentNullException(nameof(registration));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _settings.PropertyChanged += OnSettingChanged;
    }

    /// <summary>
    /// Moves the registration of the portable app to the package before this process may hand over
    /// to a running one and end. The portable app does nothing here.
    /// </summary>
    public static void SynchronizeBeforeHandoff(AppSettings settings, StartupRegistrationService registration)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(registration);
        if (settings.StandsInForUnreadFile)
        {
            return;
        }

        try
        {
            registration.SynchronizePackagedBeforeInstanceHandoff(settings.StartWithWindows);
        }
        catch (Exception exception) when (IsRegistrationFailure(exception))
        {
            // This may be a second process, which cannot show errors. The registration of the
            // portable app stays in place, and the first process tries again when it starts.
        }
    }

    /// <summary>
    /// Repairs the registration at start without telling the user about a failure. It stays as it
    /// is when the choice of the user is not known.
    /// </summary>
    public void SynchronizeAtStart()
    {
        if (!_settings.StandsInForUnreadFile)
        {
            TryRegister();
        }
    }

    public void Dispose() => _settings.PropertyChanged -= OnSettingChanged;

    private static bool IsRegistrationFailure(Exception exception) => exception
        is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException;

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isReverting || e.PropertyName != nameof(AppSettings.StartWithWindows))
        {
            return;
        }

        if (!_autoSave.SaveNow())
        {
            Revert(!_settings.StartWithWindows);
            _dialogs.Warn("Settings.PersistenceErrorTitle", "App.StartupNotSavedDetail");
            return;
        }

        if (!TryRegister())
        {
            _dialogs.Warn("App.StartupRegistrationFailedTitle", "App.StartupRegistrationFailedDetail");
        }
    }

    private bool TryRegister()
    {
        bool? registered = null;
        try
        {
            registered = _registration.IsEnabled();
            _registration.SetEnabled(_settings.StartWithWindows);
            return true;
        }
        catch (Exception exception) when (IsRegistrationFailure(exception))
        {
            if (registered is { } previous)
            {
                Revert(previous);
            }

            return false;
        }
    }

    private void Revert(bool value)
    {
        _isReverting = true;
        try
        {
            _settings.StartWithWindows = value;
        }
        finally
        {
            _isReverting = false;
        }
    }
}
