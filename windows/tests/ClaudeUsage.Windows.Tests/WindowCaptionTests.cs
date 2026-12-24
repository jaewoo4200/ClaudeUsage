using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The title bar that Windows draws follows the appearance of the app.</summary>
public sealed class WindowCaptionTests
{
    private const int UseImmersiveDarkMode = 20;

    [Theory]
    [InlineData(AppearanceMode.Light, false)]
    [InlineData(AppearanceMode.Dark, true)]
    public void TheTitleBarOpensInTheChosenAppearance(AppearanceMode appearance, bool dark) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Appearance = appearance });
        using var host = new SettingsWindowHost(fixture);

        Assert.Equal(dark, HasDarkTitleBar(host));
    });

    [Fact]
    public void TheTitleBarFollowsAChangeWhileTheWindowIsOpen() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Appearance = AppearanceMode.Light });
        using var host = new SettingsWindowHost(fixture);

        fixture.Settings.Appearance = AppearanceMode.Dark;
        host.Settle();
        Assert.True(HasDarkTitleBar(host));

        fixture.Settings.Appearance = AppearanceMode.Light;
        host.Settle();
        Assert.False(HasDarkTitleBar(host));
    });

    [Fact]
    public void AContrastThemeKeepsItsOwnTitleBar() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Appearance = AppearanceMode.Dark });
        using var host = new SettingsWindowHost(fixture);

        host.UseContrastTheme(true);
        Assert.False(HasDarkTitleBar(host));

        host.UseContrastTheme(false);
        Assert.True(HasDarkTitleBar(host));
    });

    [Fact]
    public void TheOtherWindowsFollowTheAppearanceToo() => WpfTestHost.Run(() =>
    {
        using var fixture = new HistoryDashboardFixture();
        fixture.Settings.Appearance = AppearanceMode.Dark;
        using var viewModel = fixture.CreateViewModel();
        Window[] windows =
        [
            new UsageHistoryDashboardWindow(viewModel, static () => { }),
            new UpdatePromptWindow(
                fixture.Settings,
                "1.8.2",
                new AvailableUpdate(new ReleaseVersion(1, 9, 0), "windows-v1.9.0", new Uri("https://example.com/"))),
            new ClaudeLoginPopupWindow(),
        ];
        foreach (var window in windows)
        {
            ThemeResourceManager.ApplyResources(window.Resources, fixture.Settings, highContrast: false);
            _ = new WindowInteropHelper(window).EnsureHandle();

            Assert.True(HasDarkTitleBar(window), window.GetType().Name);
            window.Close();
        }
    });

    private static bool HasDarkTitleBar(SettingsWindowHost host) => HasDarkTitleBar(host.Window);

    private static bool HasDarkTitleBar(Window owner)
    {
        var window = new WindowInteropHelper(owner).Handle;
        Marshal.ThrowExceptionForHR(DwmGetWindowAttribute(window, UseImmersiveDarkMode, out var dark, sizeof(int)));
        return dark != 0;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
}
