using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>Which widget window this is. Every kind but Combined shows one service.</summary>
public enum WidgetPanelKind
{
    Combined,
    Claude,
    Codex,
    Gemini,
}

public static class WidgetPanelKindExtensions
{
    /// <summary>The single service this window shows, or null for the combined window.</summary>
    public static UsageProvider? Provider(this WidgetPanelKind kind) => kind switch
    {
        WidgetPanelKind.Combined => null,
        WidgetPanelKind.Claude => UsageProvider.Claude,
        WidgetPanelKind.Codex => UsageProvider.Codex,
        WidgetPanelKind.Gemini => UsageProvider.Gemini,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static WidgetPanelKind PanelKind(this UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => WidgetPanelKind.Claude,
        UsageProvider.Codex => WidgetPanelKind.Codex,
        UsageProvider.Gemini => WidgetPanelKind.Gemini,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };
}
