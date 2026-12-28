using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using ClaudeUsage.Core.History;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using Forms = System.Windows.Forms;

namespace ClaudeUsage.Windows.Tests;

public sealed class NativeWindowIntegrationTests
{
    private const int StandardWindowWorkAreaMargin = 12;
    private const uint WmEnterSizeMove = 0x0231;
    private const uint WmExitSizeMove = 0x0232;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    [Fact]
    public void HistoryWindowMovesAndResizesWithinTheNativeWorkArea()
    {
        WpfTestHost.Run(() =>
        {
            var historyPath = Path.Combine(
                Path.GetTempPath(),
                $"claudeusage-native-history-{Guid.NewGuid():N}.json");
            var settings = new AppSettings
            {
                Appearance = AppearanceMode.Light,
                Language = AppLanguage.English,
            };
            using var usage = new UsageStore(settings);
            using var viewModel = new UsageHistoryDashboardViewModel(
                new UsageHistoryStore(historyPath),
                usage,
                settings);
            var window = new UsageHistoryDashboardWindow(viewModel, () => { })
            {
                Opacity = 0,
                ShowActivated = false,
            };

            try
            {
                AssertWindowMovesAndResizesWithinNativeWorkArea(
                    window,
                    System.Windows.ResizeMode.CanResize,
                    assertUserResizable: true);
            }
            finally
            {
                if (window.IsLoaded)
                {
                    window.Close();
                }

                ThemeResourceManager.Shutdown();
                if (File.Exists(historyPath))
                {
                    File.Delete(historyPath);
                }
            }
        });
    }

    [Fact]
    public void SettingsWindowMovesWithinTheNativeWorkAreaAndKeepsMacResizePolicy()
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new SurfaceFixture();
            var window = new SettingsWindow(fixture.Context, fixture.SettingsServices)
            {
                Opacity = 0,
                ShowActivated = false,
            };

            try
            {
                AssertWindowMovesAndResizesWithinNativeWorkArea(
                    window,
                    System.Windows.ResizeMode.CanMinimize,
                    assertUserResizable: false);
            }
            finally
            {
                if (window.IsLoaded)
                {
                    window.Close();
                }

                ThemeResourceManager.Shutdown();
            }
        });
    }

    private static void AssertWindowMovesAndResizesWithinNativeWorkArea(
        System.Windows.Window window,
        System.Windows.ResizeMode expectedResizeMode,
        bool assertUserResizable)
    {
        window.Show();
        var handle = new WindowInteropHelper(window).Handle;
        Assert.NotEqual(IntPtr.Zero, handle);
        Assert.True(IsWindow(handle));
        Assert.Equal(expectedResizeMode, window.ResizeMode);

        var initialBounds = StabilizeWindow(window);
        var screen = Forms.Screen.FromHandle(handle);
        AssertInsideWorkArea(
            initialBounds,
            screen.WorkingArea,
            StandardWindowWorkAreaMargin);
        Assert.True(window.MinWidth > 0);
        Assert.True(window.MinHeight > 0);
        Assert.True(window.MaxWidth >= window.MinWidth);
        Assert.True(window.MaxHeight >= window.MinHeight);

        var offscreenLeft = Forms.Screen.AllScreens.Max(
            candidate => candidate.WorkingArea.Right) + 1_000;
        var offscreenTop = Forms.Screen.AllScreens.Max(
            candidate => candidate.WorkingArea.Bottom) + 1_000;
        _ = SendMessage(handle, WmEnterSizeMove, IntPtr.Zero, IntPtr.Zero);
        Assert.True(SetWindowPos(
            handle,
            IntPtr.Zero,
            offscreenLeft,
            offscreenTop,
            0,
            0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate));
        window.UpdateLayout();
        FlushDispatcher(window.Dispatcher);
        Assert.True(GetWindowRect(handle, out var boundsDuringNativeMove));
        Assert.Equal(offscreenLeft, boundsDuringNativeMove.Left);
        Assert.Equal(offscreenTop, boundsDuringNativeMove.Top);
        Assert.DoesNotContain(
            Forms.Screen.AllScreens,
            candidate => Intersects(boundsDuringNativeMove, candidate.WorkingArea));

        _ = SendMessage(handle, WmExitSizeMove, IntPtr.Zero, IntPtr.Zero);
        var boundsAfterNativeMove = StabilizeWindow(window);
        var screenAfterNativeMove = Forms.Screen.FromHandle(handle);
        Assert.False(HaveSameBounds(boundsDuringNativeMove, boundsAfterNativeMove));
        AssertInsideWorkArea(
            boundsAfterNativeMove,
            screenAfterNativeMove.WorkingArea,
            StandardWindowWorkAreaMargin);
        if (!assertUserResizable)
        {
            Assert.Equal(
                initialBounds.Right - initialBounds.Left,
                boundsAfterNativeMove.Right - boundsAfterNativeMove.Left);
            Assert.Equal(
                initialBounds.Bottom - initialBounds.Top,
                boundsAfterNativeMove.Bottom - boundsAfterNativeMove.Top);
            return;
        }

        Assert.True(SetWindowPos(
            handle,
            IntPtr.Zero,
            initialBounds.Left,
            initialBounds.Top,
            1,
            1,
            SwpNoZOrder | SwpNoActivate));
        var minimumBounds = StabilizeWindow(window);
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        Assert.True(
            minimumBounds.Right - minimumBounds.Left
            >= Math.Floor(window.MinWidth * dpi.DpiScaleX) - 2);
        Assert.True(
            minimumBounds.Bottom - minimumBounds.Top
            >= Math.Floor(window.MinHeight * dpi.DpiScaleY) - 2);

        Assert.True(SetWindowPos(
            handle,
            IntPtr.Zero,
            Forms.Screen.AllScreens.Max(candidate => candidate.WorkingArea.Right) + 1_000,
            Forms.Screen.AllScreens.Max(candidate => candidate.WorkingArea.Bottom) + 1_000,
            Math.Max(1, screen.WorkingArea.Width * 2),
            Math.Max(1, screen.WorkingArea.Height * 2),
            SwpNoZOrder | SwpNoActivate));
        Assert.True(GetWindowRect(handle, out var movedAndResizedBounds));
        Assert.DoesNotContain(
            Forms.Screen.AllScreens,
            candidate => Intersects(movedAndResizedBounds, candidate.WorkingArea));
        var maximumBounds = StabilizeWindow(window);
        var finalScreen = Forms.Screen.FromHandle(handle);
        Assert.False(HaveSameBounds(movedAndResizedBounds, maximumBounds));
        AssertInsideWorkArea(
            maximumBounds,
            finalScreen.WorkingArea,
            StandardWindowWorkAreaMargin);
        dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        Assert.True(
            maximumBounds.Right - maximumBounds.Left
            <= Math.Ceiling(window.MaxWidth * dpi.DpiScaleX) + 2);
        Assert.True(
            maximumBounds.Bottom - maximumBounds.Top
            <= Math.Ceiling(window.MaxHeight * dpi.DpiScaleY) + 2);
    }

    private static void AssertInsideWorkArea(
        NativeRect bounds,
        System.Drawing.Rectangle workArea,
        int margin)
    {
        Assert.True(
            bounds.Left >= workArea.Left + margin,
            $"Left edge is outside the work area: {Format(bounds)} in {workArea}.");
        Assert.True(
            bounds.Top >= workArea.Top + margin,
            $"Top edge is outside the work area: {Format(bounds)} in {workArea}.");
        Assert.True(
            bounds.Right <= workArea.Right - margin,
            $"Right edge is outside the work area: {Format(bounds)} in {workArea}.");
        Assert.True(
            bounds.Bottom <= workArea.Bottom - margin,
            $"Bottom edge is outside the work area: {Format(bounds)} in {workArea}.");
    }

    private static string Format(NativeRect bounds) =>
        $"({bounds.Left},{bounds.Top})-({bounds.Right},{bounds.Bottom})";

    private static NativeRect StabilizeWindow(System.Windows.Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        Assert.NotEqual(IntPtr.Zero, handle);
        NativeRect? previous = null;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            window.UpdateLayout();
            FlushDispatcher(window.Dispatcher);
            Assert.True(GetWindowRect(handle, out var current));
            if (previous is { } prior && HaveSameBounds(prior, current))
            {
                return current;
            }

            previous = current;
        }

        throw new InvalidOperationException(
            $"The native window bounds did not stabilize; last bounds were {Format(previous!.Value)}.");
    }

    private static bool HaveSameBounds(NativeRect left, NativeRect right) =>
        left.Left == right.Left
        && left.Top == right.Top
        && left.Right == right.Right
        && left.Bottom == right.Bottom;

    private static bool Intersects(
        NativeRect bounds,
        System.Drawing.Rectangle rectangle) =>
        bounds.Left < rectangle.Right
        && bounds.Right > rectangle.Left
        && bounds.Top < rectangle.Bottom
        && bounds.Bottom > rectangle.Top;

    private static void FlushDispatcher(Dispatcher dispatcher) =>
        dispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rectangle);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(
        IntPtr window,
        uint message,
        IntPtr wordParameter,
        IntPtr longParameter);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr window,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
