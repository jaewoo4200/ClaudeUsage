using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// What a user can start from any surface (dropdown, tray, widget, settings). Surfaces depend on
/// this instead of raising their own events, so every entry point behaves the same.
/// </summary>
public interface IAppActions
{
    /// <summary>Reads every visible service again now.</summary>
    void Refresh();

    void OpenSettings();

    void OpenHistory();

    /// <summary>Opens the Codex usage page, where reset passes are spent.</summary>
    void OpenCodexUsagePage();

    void OpenClaudeLogin();

    /// <summary>Asks for confirmation, then removes the saved Claude session.</summary>
    void DisconnectClaude();

    void OpenGeminiConnection();

    void ShowFlyout();

    /// <summary>What a click on the tray icon does.</summary>
    void ToggleFlyout();

    void ToggleWidgets();

    /// <summary>Hides every widget window and remembers that they are off.</summary>
    void HideWidgets();

    /// <summary>
    /// Hides one widget window until widgets are shown again. Service visibility does not change.
    /// </summary>
    void HideWidget(WidgetPanelKind panel);

    /// <summary>Asks for confirmation, then deletes the local usage history.</summary>
    void ClearHistory();

    void ToggleStartWithWindows();

    /// <summary>Lets the user point to codex.exe when it is not found automatically.</summary>
    void ChooseCodexExecutable();

    void CheckForUpdates();

    /// <summary>Opens a page in the default browser. Only https addresses are accepted.</summary>
    void OpenWebPage(Uri address);

    void Quit();
}
