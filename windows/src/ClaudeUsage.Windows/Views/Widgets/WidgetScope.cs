using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>What all parts of one widget share.</summary>
/// <param name="Context">Readings, settings and actions of the app.</param>
/// <param name="Breakdown">Whether this widget shows the weekly mix.</param>
/// <param name="Interaction">The press or drag going on in this widget.</param>
/// <param name="Hide">Hides this widget.</param>
internal sealed record WidgetScope(
    SurfaceContext Context,
    WidgetBreakdownPresentation Breakdown,
    WidgetInteraction Interaction,
    Action Hide)
{
    public UsageStore Store => Context.Store;

    public AppSettings Settings => Context.Settings;
}
