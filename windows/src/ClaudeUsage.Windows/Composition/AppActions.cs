using System.IO;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Composition;

/// <summary>
/// Carries out what the user starts from any surface. In diagnostic modes everything that would
/// reach the network, a browser, a stored session or the registry does nothing.
/// </summary>
internal sealed class AppActions(
    AppServices services,
    AppDialogs dialogs,
    ClaudeSignIn claudeSignIn,
    Action quit) : IAppActions
{
    private AppWindows? _windows;

    private AppWindows Windows => _windows
        ?? throw new InvalidOperationException("The windows were not created yet.");

    /// <summary>The windows need these actions, so they are handed over after both exist.</summary>
    public void Attach(AppWindows windows) => _windows = windows;

    public void Refresh()
    {
        if (!services.IsDiagnostic)
        {
            _ = services.Refresher.RefreshAsync();
        }
    }

    public void OpenSettings() => Windows.ShowSettings();

    public void OpenHistory() => Windows.ShowHistory();

    public void OpenCodexUsagePage() => OpenWebPage(WebPages.CodexUsage);

    public void OpenClaudeLogin()
    {
        if (!services.IsDiagnostic)
        {
            _ = claudeSignIn.OpenAsync();
        }
    }

    public void DisconnectClaude()
    {
        if (!services.IsDiagnostic && dialogs.Confirm(
            "Settings.ClaudeLogoutConfirmTitle",
            "Settings.ClaudeLogoutConfirmMessage"))
        {
            _ = claudeSignIn.SignOutAsync();
        }
    }

    public void OpenGeminiConnection()
    {
        if (!services.IsDiagnostic)
        {
            Windows.ShowGeminiConnection();
        }
    }

    public void ShowFlyout() => Windows.Flyout.ShowNearNotificationArea();

    public void ToggleFlyout() => Windows.Flyout.ToggleVisibility();

    public void ToggleWidgets() =>
        services.Settings.FloatingWidgetVisible = !services.Settings.FloatingWidgetVisible;

    public void HideWidgets() => services.Settings.FloatingWidgetVisible = false;

    public void HideWidget(WidgetPanelKind panel) => Windows.Widgets.Hide(panel);

    public void ClearHistory()
    {
        if (dialogs.Confirm("Settings.ClearHistoryConfirmTitle", "Settings.ClearHistoryConfirmMessage"))
        {
            _ = ClearHistoryAsync();
        }
    }

    public void ToggleStartWithWindows()
    {
        if (!services.IsDiagnostic)
        {
            services.Settings.StartWithWindows = !services.Settings.StartWithWindows;
        }
    }

    public void ChooseCodexExecutable()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = ThemeResourceManager.GetString("Flyout.CodexPickerTitle", "Choose Codex executable"),
            Filter = ThemeResourceManager.GetString(
                "Flyout.CodexPickerFilter",
                "Codex executable (codex.exe)|codex.exe|Executable files (*.exe)|*.exe"),
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dialog.ShowDialog() == true)
        {
            services.Settings.CodexExecutablePath = dialog.FileName;
            Refresh();
        }
    }

    public void CheckForUpdates()
    {
        if (!services.IsDiagnostic)
        {
            _ = services.Updates.CheckAsync(manual: true);
        }
    }

    public void OpenWebPage(Uri address)
    {
        if (!services.IsDiagnostic && !WebPages.TryOpen(address))
        {
            dialogs.Warn("App.OpenPageFailedTitle", "App.OpenPageFailedDetail");
        }
    }

    public void Quit() => quit();

    private async Task ClearHistoryAsync()
    {
        try
        {
            await Task.Run(services.History.Clear);
            services.Store.NotifyChanged();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            dialogs.Fail("App.HistoryClearFailedTitle", "App.HistoryClearFailedDetail");
        }
    }
}
