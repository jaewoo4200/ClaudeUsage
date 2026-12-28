using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Tests;

public sealed class SurfaceActivityTests
{
    [Fact]
    public void ReportsEveryChangeOfVisibilityOnceAndInOrder() => WpfTestHost.Run(() =>
    {
        var surface = new Border { Width = 10, Height = 10 };
        List<bool> events = [];
        _ = new SurfaceActivity(surface, events.Add);
        using var host = new WpfTestHost(new AppSettings(), surface);

        host.Show();
        host.Hide();
        host.Show();
        surface.Visibility = Visibility.Collapsed;
        host.Settle();
        surface.Visibility = Visibility.Visible;
        host.Settle();
        host.Window.Close();

        Assert.Equal([true, false, true, false, true, false], events);
    });

    [Fact]
    public void AMinimisedWindowIsNotActive() => WpfTestHost.Run(() =>
    {
        var surface = new Border { Width = 10, Height = 10 };
        List<bool> events = [];
        var activity = new SurfaceActivity(surface, events.Add);
        using var host = new WpfTestHost(new AppSettings(), surface);
        host.Show();

        host.Window.WindowState = WindowState.Minimized;
        host.Settle();
        Assert.False(activity.IsActive);
        host.Window.WindowState = WindowState.Normal;
        host.Settle();

        Assert.Equal([true, false, true], events);
    });

    [Fact]
    public void ALockedScreenAndAnotherDesktopStopTheSurface() => WpfTestHost.Run(() =>
    {
        nint cloaked = 0;
        var screen = new ScreenState(window => window == cloaked);
        var surface = new Border { Width = 10, Height = 10 };
        List<bool> events = [];
        _ = new SurfaceActivity(surface, events.Add, screen);
        using var host = new WpfTestHost(new AppSettings(), surface);
        host.Show();

        screen.OnSessionSwitch(SessionSwitchReason.SessionLock);
        host.Settle();
        screen.OnSessionSwitch(SessionSwitchReason.SessionUnlock);
        host.Settle();
        cloaked = new WindowInteropHelper(host.Window).Handle;
        screen.OnWindowCloakChanged();
        host.Settle();
        cloaked = 0;
        screen.OnWindowCloakChanged();
        host.Settle();

        Assert.Equal([true, false, true, false, true], events);
    });

    [Fact]
    public void StartsWithTheCurrentStateOfAnElementThatIsAlreadyShown() => WpfTestHost.Run(() =>
    {
        var surface = new Border { Width = 10, Height = 10 };
        using var host = new WpfTestHost(new AppSettings(), surface);
        host.Show();

        var activity = new SurfaceActivity(surface, static _ => { });

        Assert.True(activity.IsActive);
    });
}
