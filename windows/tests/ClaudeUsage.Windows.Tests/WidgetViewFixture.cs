using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using ClaudeUsage.Windows.Views.Widgets;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

/// <summary>One widget card in a real window, with invented readings.</summary>
internal sealed class WidgetViewFixture : IDisposable
{
    public WidgetViewFixture(
        AppSettings? settings = null,
        WidgetPanelKind kind = WidgetPanelKind.Combined,
        TimeProvider? time = null,
        bool hasReadings = true)
    {
        Surface = new SurfaceFixture(settings ?? CreateSettings(), time, hasReadings);
        View = new WidgetView(Surface.Context, kind, Interaction, () => Surface.Actions.HideWidget(kind));
        Host = new WpfTestHost(Surface.Settings, View);
        Host.Show();
    }

    public SurfaceFixture Surface { get; }

    public WidgetInteraction Interaction { get; } = new();

    public WidgetView View { get; }

    public WpfTestHost Host { get; }

    public AppSettings Settings => Surface.Settings;

    public UsageStore Store => Surface.Store;

    public WidgetLayoutView Layout => View.CurrentLayout;

    public IEnumerable<ProviderWidgetSection> Sections => Find<ProviderWidgetSection>();

    /// <summary>The services of <paramref name="providers"/> are visible, all others are not.</summary>
    public static AppSettings CreateSettings(
        WidgetLayoutMode layout = WidgetLayoutMode.Stacked,
        ThemeKind theme = ThemeKind.Daangn,
        AppLanguage language = AppLanguage.English,
        params UsageProvider[] providers)
    {
        UsageProvider[] visible = providers.Length == 0 ? [UsageProvider.Claude, UsageProvider.Codex] : providers;

        // The last visible service cannot be switched off, so the wanted ones come first.
        var settings = new AppSettings
        {
            WidgetLayout = layout,
            Theme = theme,
            Language = language,
            Appearance = AppearanceMode.Light,
        };
        foreach (var isVisible in new[] { true, false })
        {
            foreach (var provider in Enum.GetValues<UsageProvider>().Where(item => visible.Contains(item) == isVisible))
            {
                Show(settings, provider, isVisible);
            }
        }

        return settings;
    }

    public static void Show(AppSettings settings, UsageProvider provider, bool isVisible)
    {
        switch (provider)
        {
            case UsageProvider.Claude:
                settings.ClaudeVisible = isVisible;
                break;
            case UsageProvider.Codex:
                settings.CodexVisible = isVisible;
                break;
            default:
                settings.GeminiVisible = isVisible;
                break;
        }
    }

    public IEnumerable<T> Find<T>()
        where T : DependencyObject => WpfTestHost.Descendants<T>(View);

    public FrameworkElement? FindById(string automationId) => Find<FrameworkElement>()
        .FirstOrDefault(element => element.IsVisible && AutomationProperties.GetAutomationId(element) == automationId);

    public void Click(string automationId)
    {
        var button = Assert.IsAssignableFrom<Button>(FindById(automationId));
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        Host.Settle();
    }

    public void Raise(UIElement element, RoutedEvent pointerEvent)
    {
        element.RaiseEvent(new System.Windows.Input.MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = pointerEvent });
        Host.Settle();
    }

    public void Dispose()
    {
        View.Dispose();
        Host.Dispose();
        Surface.Dispose();
    }
}
