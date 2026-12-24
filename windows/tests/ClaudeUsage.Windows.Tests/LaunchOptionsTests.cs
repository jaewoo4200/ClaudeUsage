using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Diagnostics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class LaunchOptionsTests
{
    [Theory]
    [InlineData("--screenshot", LaunchMode.FlyoutScreenshot)]
    [InlineData("--SCREENSHOT-SETTINGS", LaunchMode.SettingsScreenshot)]
    [InlineData("--screenshot-history", LaunchMode.HistoryScreenshot)]
    [InlineData("--screenshot-widget", LaunchMode.WidgetScreenshot)]
    [InlineData("--runtime-smoke", LaunchMode.RuntimeSmoke)]
    [InlineData("--background", LaunchMode.Normal)]
    public void EachArgumentSelectsItsMode(string argument, LaunchMode expected) =>
        Assert.Equal(expected, LaunchOptions.Parse([argument]).Mode);

    [Fact]
    public void ADiagnosticStartUsesDefaultsAndTheLookFromTheCommandLine()
    {
        var defaults = new AppSettings();

        var settings = LaunchOptions.Parse(
            [
                "--screenshot-widget",
                "--theme=aura",
                "--layout=99",
                "--language=klingon",
                "--gemini=on",
                "--codex=off",
            ])
            .CreateDiagnosticSettings();

        Assert.Equal(ThemeKind.Aura, settings.Theme);
        Assert.Equal(defaults.WidgetLayout, settings.WidgetLayout);
        Assert.Equal(defaults.Language, settings.Language);
        Assert.Equal([UsageProvider.Claude, UsageProvider.Gemini], settings.VisibleProviders);
        Assert.True(settings.UsageHistoryEnabled);
    }

    [Theory]
    [InlineData("--screenshot", "shot.png")]
    [InlineData("--runtime-smoke", null)]
    [InlineData("--background", null)]
    public void OnlyScreenshotModesWriteAFile(string mode, string? expected) =>
        Assert.Equal(expected, LaunchOptions.Parse([mode, "--output=shot.png"]).ScreenshotPath);

    [Fact]
    public void VisualTestDataLoadsEveryProviderAndABreakdown()
    {
        using var store = new UsageStore(new AppSettings { GeminiVisible = true, UsageHistoryEnabled = true });

        VisualTestData.Fill(store);

        Assert.All(Enum.GetValues<UsageProvider>(), provider => Assert.NotEmpty(store.MetricsFor(provider)));
        Assert.NotNull(store.ClaudeWeeklyBreakdown);
        Assert.NotNull(store.TodayTokens().Total);
        var sampleTimes = VisualTestData.History(store.Now).Select(entry => entry.At).ToArray();
        Assert.Equal(sampleTimes.Order(), sampleTimes);
    }
}
