using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Runs the token controls with the app's own resources and invented readings.</summary>
internal static class TokenControlHost
{
    public static IEnumerable<ThemeKind> Themes => Enum.GetValues<ThemeKind>();

    public static void LoadBoth(UsageStore store)
    {
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex(todayTokens: 2_875_919));
        store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(
            12_400,
            UsageSamples.Now,
            new TokenCostEstimate(UsageSamples.Now, 12.34, PricedRecords: 10, UnpricedRecords: 2));
        store.CodexLocalCost = new TokenCostEstimate(
            UsageSamples.Now,
            23.45,
            PricedRecords: 20,
            UnpricedRecords: 3);
    }

    public static void ApplyResources(FrameworkElement host, AppSettings settings, bool highContrast = false)
    {
        host.Resources.MergedDictionaries.Clear();
        host.Resources.MergedDictionaries.Add(Load("Resources/Colors.xaml"));
        host.Resources.MergedDictionaries.Add(Load("Resources/Controls.xaml"));
        ThemeResourceManager.ApplyResources(host.Resources, settings, highContrast);
    }

    public static void Layout(FrameworkElement element, double width = double.PositiveInfinity)
    {
        element.Measure(new System.Windows.Size(width, double.PositiveInfinity));
        element.Arrange(new Rect(element.DesiredSize));
        element.UpdateLayout();
    }

    public static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in Descendants<T>(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>Lets queued work finish, such as the Loaded event of a new window.</summary>
    public static void Pump() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>
    /// Loads a dictionary of the app. <c>ResourceDictionary.Source</c> would only work after something
    /// else has used the <c>Application</c> class, which registers the addresses of resources.
    /// </summary>
    public static ResourceDictionary Load(string path) =>
        (ResourceDictionary)System.Windows.Application.LoadComponent(
            new Uri($"/ClaudeUsage.Windows;component/{path}", UriKind.Relative));
}

/// <summary>Remembers the pages that a surface asked to open.</summary>
internal sealed class PriceLinkActions : IAppActions
{
    public List<Uri> OpenedPages { get; } = [];

    public void OpenWebPage(Uri address) => OpenedPages.Add(address);

    public void Refresh() => throw Unexpected();

    public void OpenSettings() => throw Unexpected();

    public void OpenHistory() => throw Unexpected();

    public void OpenCodexUsagePage() => throw Unexpected();

    public void OpenClaudeLogin() => throw Unexpected();

    public void DisconnectClaude() => throw Unexpected();

    public void OpenGeminiConnection() => throw Unexpected();

    public void ShowFlyout() => throw Unexpected();

    public void ToggleFlyout() => throw Unexpected();

    public void ChooseCodexExecutable() => throw Unexpected();

    public void ToggleWidgets() => throw Unexpected();

    public void HideWidgets() => throw Unexpected();

    public void HideWidget(WidgetPanelKind panel) => throw Unexpected();

    public void ClearHistory() => throw Unexpected();

    public void ToggleStartWithWindows() => throw Unexpected();

    public void CheckForUpdates() => throw Unexpected();

    public void Quit() => throw Unexpected();

    private static InvalidOperationException Unexpected() => new("Token surfaces only open price pages.");
}
