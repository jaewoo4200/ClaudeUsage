using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using ClaudeUsage.Windows.Composition;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Diagnostics;

/// <summary>
/// Checks in a packaged build that every window opens and that the countdown timer runs, writes
/// one line with the result and ends the app with 0 or 1.
/// </summary>
internal sealed class RuntimeSmokeTest(AppWindows windows, string? resultPath)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(2.4);

    public async Task RunAsync(Action<int> shutdown)
    {
        ArgumentNullException.ThrowIfNull(shutdown);
        try
        {
            var ticks = await CountTicksAsync();
            var failures = FindFailures(ticks);
            if (failures.Count > 0)
            {
                throw new InvalidOperationException(string.Join(" ", failures));
            }

            WriteResult("PASS: flyout, settings, history, widget, and countdown initialized.");
            shutdown(0);
        }
        catch (Exception exception)
        {
            WriteResult($"FAIL: {exception.GetType().Name}: {exception.GetBaseException().Message}");
            shutdown(1);
        }
    }

    private static async Task<int> CountTicksAsync()
    {
        await Dispatcher.CurrentDispatcher.InvokeAsync(static () => { }, DispatcherPriority.ApplicationIdle);
        var ticks = -1;
        using (CountdownClock.Shared.Subscribe(now =>
        {
            ticks++;
            return now + TickInterval;
        }))
        {
            await Task.Delay(Duration);
        }

        return ticks;
    }

    private List<string> FindFailures(int ticks)
    {
        var expected = new (string Name, Window? Window)[]
        {
            ("flyout", windows.Flyout),
            ("settings", windows.Settings),
            ("history", windows.History),
            ("widget", windows.Widgets.VisibleWindows.FirstOrDefault()),
        };
        var missing = expected.Where(item => !IsShown(item.Window)).Select(item => item.Name).ToArray();
        var failures = new List<string>();
        if (missing.Length > 0)
        {
            failures.Add($"Windows did not open: {string.Join(", ", missing)}.");
        }

        if (ticks < 1)
        {
            failures.Add("The countdown timer did not run.");
        }

        return failures;
    }

    private static bool IsShown(Window? window) =>
        window is { IsLoaded: true, IsVisible: true, ActualWidth: > 0, ActualHeight: > 0 }
        && new WindowInteropHelper(window).Handle != IntPtr.Zero;

    private void WriteResult(string result)
    {
        if (string.IsNullOrWhiteSpace(resultPath))
        {
            return;
        }

        try
        {
            var fullPath = Path.GetFullPath(resultPath);
            if (Path.GetDirectoryName(fullPath) is { Length: > 0 } directory)
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(fullPath, result);
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or SecurityException)
        {
            // The exit code still tells the caller.
        }
    }
}
