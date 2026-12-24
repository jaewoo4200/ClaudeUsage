using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Remembers what a surface asked the app to do, by the name of the action.</summary>
internal sealed class RecordingAppActions : IAppActions
{
    private readonly List<string> _calls = [];

    public IReadOnlyList<string> Calls => _calls;

    public List<Uri> OpenedPages { get; } = [];

    public List<WidgetPanelKind> HiddenWidgets { get; } = [];

    public void Refresh() => _calls.Add(nameof(Refresh));

    public void OpenSettings() => _calls.Add(nameof(OpenSettings));

    public void OpenHistory() => _calls.Add(nameof(OpenHistory));

    public void OpenCodexUsagePage() => _calls.Add(nameof(OpenCodexUsagePage));

    public void OpenClaudeLogin() => _calls.Add(nameof(OpenClaudeLogin));

    public void DisconnectClaude() => _calls.Add(nameof(DisconnectClaude));

    public void OpenGeminiConnection() => _calls.Add(nameof(OpenGeminiConnection));

    public void ShowFlyout() => _calls.Add(nameof(ShowFlyout));

    public void ToggleFlyout() => _calls.Add(nameof(ToggleFlyout));

    public void ToggleWidgets() => _calls.Add(nameof(ToggleWidgets));

    public void HideWidgets() => _calls.Add(nameof(HideWidgets));

    public void HideWidget(WidgetPanelKind panel)
    {
        _calls.Add(nameof(HideWidget));
        HiddenWidgets.Add(panel);
    }

    public void ClearHistory() => _calls.Add(nameof(ClearHistory));

    public void ToggleStartWithWindows() => _calls.Add(nameof(ToggleStartWithWindows));

    public void ChooseCodexExecutable() => _calls.Add(nameof(ChooseCodexExecutable));

    public void CheckForUpdates() => _calls.Add(nameof(CheckForUpdates));

    public void OpenWebPage(Uri address)
    {
        _calls.Add(nameof(OpenWebPage));
        OpenedPages.Add(address);
    }

    public void Quit() => _calls.Add(nameof(Quit));
}
