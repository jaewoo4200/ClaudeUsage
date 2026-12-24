using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services;

/// <summary>Decides which widget windows the settings ask for, as on macOS.</summary>
internal static class WidgetWindowPlanner
{
    /// <summary>
    /// One combined window, except for the separate layout with several visible services. There
    /// every service that is switched on gets its own window, in the order Claude, Codex, Gemini.
    /// </summary>
    public static IReadOnlyList<WidgetPanelKind> Kinds(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.UsesSeparateWindows || settings.OnlyVisibleProvider is not null)
        {
            return [WidgetPanelKind.Combined];
        }

        WidgetPanelKind[] kinds =
        [
            .. settings.VisibleProviders
                .Where(settings.IsSeparateWidgetEnabled)
                .Select(provider => provider.PanelKind()),
        ];
        return kinds.Length == 0 ? [WidgetPanelKind.Combined] : kinds;
    }
}
