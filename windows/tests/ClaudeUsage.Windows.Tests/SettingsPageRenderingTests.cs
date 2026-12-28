using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Draws the whole settings page. Set CLAUDEUSAGE_RENDER_DIR to keep the pictures and compare them
/// with the macOS ones in docs/assets.
/// </summary>
public sealed class SettingsPageRenderingTests
{
    [Theory]
    [InlineData(ThemeKind.Daangn, AppearanceMode.Light, AppLanguage.Korean)]
    [InlineData(ThemeKind.Daangn, AppearanceMode.Light, AppLanguage.English)]
    [InlineData(ThemeKind.Toss, AppearanceMode.Light, AppLanguage.English)]
    [InlineData(ThemeKind.Hybrid, AppearanceMode.Dark, AppLanguage.Korean)]
    [InlineData(ThemeKind.Donut, AppearanceMode.Light, AppLanguage.Korean)]
    [InlineData(ThemeKind.Halo, AppearanceMode.Dark, AppLanguage.English)]
    [InlineData(ThemeKind.Aura, AppearanceMode.Light, AppLanguage.Korean)]
    public void EveryThemeDrawsTheWholePage(ThemeKind theme, AppearanceMode appearance, AppLanguage language) =>
        WpfTestHost.Run(() => Draw(
            new AppSettings { Theme = theme, Appearance = appearance, Language = language },
            $"settings-{theme}-{appearance}-{language}"));

    [Fact]
    public void ASplitWidgetWithOneServiceSwitchedOffDraws() => WpfTestHost.Run(() =>
    {
        var settings = new AppSettings
        {
            Language = AppLanguage.Korean,
            WidgetLayout = WidgetLayoutMode.Separate,
        };
        settings.SetProviderVisible(UsageProvider.Gemini, true);
        settings.SetProviderVisible(UsageProvider.Codex, false);
        Draw(settings, "settings-split");
    });

    [Fact]
    public void ASingleServiceDraws() => WpfTestHost.Run(() =>
    {
        var settings = new AppSettings { Language = AppLanguage.English };
        settings.SetProviderVisible(UsageProvider.Gemini, false);
        settings.SetProviderVisible(UsageProvider.Claude, false);
        Draw(settings, "settings-codex-only");
    });

    [Fact]
    public void AContrastThemeDraws() => WpfTestHost.Run(() => Draw(
        new AppSettings { Language = AppLanguage.English, WidgetLayout = WidgetLayoutMode.Separate },
        "settings-contrast",
        highContrast: true));

    [Fact]
    public void AnEmptyStoreDraws() => WpfTestHost.Run(() => Draw(
        new AppSettings { Language = AppLanguage.English },
        "settings-signed-out",
        hasReadings: false));

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void TheNotificationCardDrawsWithEveryOptionalLine(AppLanguage language) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings
        {
            Language = language,
            UsageAlertsEnabled = true,
            ResetAlertsEnabled = true,
            ConnectionAlertsEnabled = true,
            AutomaticUpdateChecks = true,
        });
        var client = new FakeNotificationClient { SettingsError = new NotificationClientException("Invented", "0x1") };
        using var notifications = new UsageNotificationService(fixture.Settings, client, store: null);
        using var host = new SettingsWindowHost(
            fixture,
            new SettingsWindowServices(fixture.History, notifications, fixture.Updates),
            fullHeight: true);
        ConnectRendering.Render(host.Surface, $"notifications-{language}");

        host.Press("OpenNotificationSettingsButton");
        ConnectRendering.Render(host.Surface, $"notifications-error-{language}");

        Assert.True(host.Find<TextBlock>("NotificationErrorText").IsVisible);
        Assert.InRange(host.Window.NotificationCard.ActualHeight, 295, 560);
    });

    private static void Draw(AppSettings settings, string name, bool highContrast = false, bool hasReadings = true)
    {
        using var fixture = new SurfaceFixture(settings, hasReadings: hasReadings);
        using var host = new SettingsWindowHost(fixture, highContrast: highContrast, fullHeight: true);

        Assert.Equal(420, host.Surface.ActualWidth);
        Assert.Equal(0, host.Scroll.ScrollableHeight);
        Assert.True(ConnectRendering.Render(host.Surface, name) > 1_000);
    }
}
