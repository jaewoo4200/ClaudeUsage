using ClaudeUsage.Core.History;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>Everything the dropdown, the widgets, the tray icon and Settings show or start.</summary>
/// <param name="Store">All readings, and the settings through <see cref="Settings"/>.</param>
/// <param name="Actions">What the user can start.</param>
/// <param name="GeminiConnection">Details for the Gemini status views.</param>
/// <param name="Companion">The one companion model of the app.</param>
/// <param name="AutoSave">Saves changed settings by itself.</param>
public sealed record SurfaceContext(
    UsageStore Store,
    IAppActions Actions,
    IGeminiConnection GeminiConnection,
    CompanionViewModel Companion,
    SettingsAutoSave AutoSave)
{
    public AppSettings Settings => Store.Settings;
}

/// <summary>What the Settings window needs besides the <see cref="SurfaceContext"/>.</summary>
/// <param name="History">For the state of the "clear history" button.</param>
/// <param name="Notifications">Permission, test notification and their messages.</param>
/// <param name="Updates">Update state. Checks start through <see cref="IAppActions.CheckForUpdates"/>.</param>
public sealed record SettingsWindowServices(
    UsageHistoryStore History,
    UsageNotificationService Notifications,
    UpdateChecker Updates);
