namespace ClaudeUsage.Windows.Services.Tray;

internal enum TrayMenuCommand
{
    OpenUsage,
    ToggleWidget,
    Refresh,
    ClaudeLogin,
    ChooseCodexExecutable,
    ToggleStartWithWindows,
    Settings,
    Quit,
}

/// <param name="StartsGroup">Whether a line separates the entry from the one above.</param>
internal sealed record TrayMenuEntry(
    TrayMenuCommand Command,
    string Text,
    bool IsChecked = false,
    bool StartsGroup = false);

/// <summary>
/// The menu of the tray icons. Its order never changes, only its texts and check marks do. macOS
/// has no such menu; it holds what is otherwise hard to reach on Windows.
/// </summary>
internal static class TrayMenu
{
    public static IReadOnlyList<TrayMenuEntry> For(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string Text(string key) => L10n.T(key, settings.Language);
        return
        [
            new(TrayMenuCommand.OpenUsage, Text("tray_open_usage")),
            new(TrayMenuCommand.ToggleWidget, Text(settings.FloatingWidgetVisible ? "hide_widget" : "show_widget")),
            new(TrayMenuCommand.Refresh, Text("tray_refresh")),
            new(TrayMenuCommand.ClaudeLogin, Text("tray_claude_login"), StartsGroup: true),
            new(TrayMenuCommand.ChooseCodexExecutable, Text("tray_choose_codex")),
            new(TrayMenuCommand.ToggleStartWithWindows, Text("tray_start_with_windows"), settings.StartWithWindows),
            new(TrayMenuCommand.Settings, Text("settings_title")),
            new(TrayMenuCommand.Quit, Text("quit"), StartsGroup: true),
        ];
    }

    public static void Run(TrayMenuCommand command, IAppActions actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        Action action = command switch
        {
            TrayMenuCommand.OpenUsage => actions.ShowFlyout,
            TrayMenuCommand.ToggleWidget => actions.ToggleWidgets,
            TrayMenuCommand.Refresh => actions.Refresh,
            TrayMenuCommand.ClaudeLogin => actions.OpenClaudeLogin,
            TrayMenuCommand.ChooseCodexExecutable => actions.ChooseCodexExecutable,
            TrayMenuCommand.ToggleStartWithWindows => actions.ToggleStartWithWindows,
            TrayMenuCommand.Settings => actions.OpenSettings,
            TrayMenuCommand.Quit => actions.Quit,
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };
        action();
    }
}
