using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Diagnostics;

/// <summary>
/// Saves what windows draw as PNG files at 200%. The windows stay invisible and never take the
/// focus, so this can run while somebody works at the PC.
/// </summary>
internal static class ScreenshotWriter
{
    private const double Scale = 2;
    private const double DeviceIndependentDpi = 96;

    /// <summary>Appearing texts and gauges animate for a moment.</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);

    /// <summary>Call it before the window is shown for the first time.</summary>
    public static void Conceal(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.Opacity = 0;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
    }

    /// <summary>
    /// Writes one file per window and ends the app with 0, or with 1 when that failed. A second
    /// window gets "-2" at the end of its name, and so on.
    /// </summary>
    public static async Task WriteAsync(IReadOnlyList<Window> windows, string path, Action<int> shutdown)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(shutdown);
        try
        {
            await Task.Delay(SettleTime);
            await Dispatcher.CurrentDispatcher.InvokeAsync(static () => { }, DispatcherPriority.ContextIdle);
            for (var index = 0; index < windows.Count; index++)
            {
                Save(windows[index], index == 0 ? path : WithSuffix(path, $"-{index + 1}"));
            }

            shutdown(windows.Count == 0 ? 1 : 0);
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Screenshot failed: {exception.Message}");
            shutdown(1);
        }
    }

    private static void Save(Window window, string path)
    {
        // The window itself is transparent. Its content is not.
        var content = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(content.ActualWidth * Scale),
            (int)Math.Ceiling(content.ActualHeight * Scale),
            DeviceIndependentDpi * Scale,
            DeviceIndependentDpi * Scale,
            PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static string WithSuffix(string path, string suffix) => Path.Combine(
        Path.GetDirectoryName(path) ?? string.Empty,
        Path.GetFileNameWithoutExtension(path) + suffix + Path.GetExtension(path));
}
