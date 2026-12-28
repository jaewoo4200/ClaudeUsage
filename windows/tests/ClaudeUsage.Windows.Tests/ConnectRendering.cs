using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Lays out a view without showing it. When CLAUDEUSAGE_RENDER_DIR names a folder, each view is
/// also written there as a PNG for looking at it.
/// </summary>
internal static class ConnectRendering
{
    private const double Scale = 2;

    /// <summary>The resources the running app gives every window.</summary>
    internal static ResourceDictionary Resources(AppSettings settings, bool highContrast = false)
    {
        var resources = new ResourceDictionary();
        foreach (var name in new[] { "Colors", "Controls" })
        {
            resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"/ClaudeUsage.Windows;component/Resources/{name}.xaml", UriKind.Relative),
            });
        }

        ThemeResourceManager.ApplyResources(resources, settings, highContrast);
        return resources;
    }

    internal static Border Host(FrameworkElement view, AppSettings settings, bool highContrast = false)
    {
        var host = new Border { Resources = Resources(settings, highContrast), Child = view };
        Layout(host);
        return host;
    }

    internal static void Layout(FrameworkElement view, double width = double.PositiveInfinity)
    {
        view.Measure(new WpfSize(width, double.PositiveInfinity));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
    }

    /// <summary>Counts pixels that differ from the first one, so an empty view is noticed.</summary>
    internal static int Render(FrameworkElement view, string name)
    {
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(view.ActualWidth * Scale),
            (int)Math.Ceiling(view.ActualHeight * Scale),
            96 * Scale,
            96 * Scale,
            PixelFormats.Pbgra32);
        bitmap.Render(view);
        if (Environment.GetEnvironmentVariable("CLAUDEUSAGE_RENDER_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(directory, name + ".png"));
            encoder.Save(file);
        }

        var pixels = new int[bitmap.PixelWidth * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * sizeof(int), 0);
        return pixels.Count(pixel => pixel != pixels[0]);
    }

    internal static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var nested in Descendants<T>(child))
            {
                yield return nested;
            }
        }
    }

    internal static T ById<T>(DependencyObject root, string automationId)
        where T : FrameworkElement =>
        Descendants<T>(root).Single(element =>
            System.Windows.Automation.AutomationProperties.GetAutomationId(element) == automationId);
}
