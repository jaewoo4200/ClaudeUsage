using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// The inside of a widget card for one arrangement and one set of visible services. The widget
/// makes a new one when either of them changes, and disposes the old one.
/// </summary>
internal abstract class WidgetLayoutView : Border, IDisposable
{
    protected WidgetLayoutView(WidgetScope scope) =>
        Scope = scope ?? throw new ArgumentNullException(nameof(scope));

    /// <summary>Whether a panel that belongs to this widget is open over it.</summary>
    public virtual bool HasOpenDetails => Sections.Any(section => section.HasOpenDetails);

    protected WidgetScope Scope { get; }

    protected abstract IEnumerable<ProviderWidgetSection> Sections { get; }

    /// <param name="chosenPage">Which service a paged widget shows first, if it is visible.</param>
    public static WidgetLayoutView Create(
        WidgetScope scope,
        WidgetLayoutMode mode,
        IReadOnlyList<UsageProvider> providers,
        UsageProvider chosenPage) => mode switch
        {
            // One service looks the same in every arrangement.
            _ when providers.Count == 1 => new StackedWidgetLayout(scope, providers),
            WidgetLayoutMode.Horizontal => new HorizontalWidgetLayout(scope, providers),
            WidgetLayoutMode.Paged => new PagedWidgetLayout(scope, providers, chosenPage),
            _ => new StackedWidgetLayout(scope, providers),
        };

    public virtual void Dispose()
    {
        foreach (var section in Sections.ToArray())
        {
            section.Dispose();
        }
    }

    protected CompanionPanel CreateCompanion(CompanionPresentationMode layout) =>
        new() { ViewModel = Scope.Context.Companion, Layout = layout };

    /// <summary>The companion of a 240 wide widget with the line above it.</summary>
    protected void AddCompanion(StackPanel content)
    {
        if (!Scope.Settings.CompanionEnabled)
        {
            return;
        }

        var companion = CreateCompanion(CompanionPresentationMode.Compact);
        companion.Margin = new System.Windows.Thickness(0, WidgetParts.Spacing, 0, 0);
        content.Children.Add(WidgetParts.HorizontalDivider());
        content.Children.Add(companion);
    }
}
