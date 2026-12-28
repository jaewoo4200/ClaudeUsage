using System.IO;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class ProviderVisibilitySettingsTests
{
    [Fact]
    public void NewInstallsShowClaudeAndCodexWithEveryOptionalFeatureOff()
    {
        var settings = new AppSettings();

        Assert.Equal([UsageProvider.Claude, UsageProvider.Codex], settings.VisibleProviders);
        Assert.Null(settings.OnlyVisibleProvider);
        Assert.False(settings.UsageAlertsEnabled);
        Assert.False(settings.ResetAlertsEnabled);
        Assert.False(settings.ConnectionAlertsEnabled);
        Assert.False(settings.AutomaticUpdateChecks);
        Assert.False(settings.WidgetBreakdownPinned);
    }

    [Fact]
    public void TheLastVisibleServiceCannotBeHidden()
    {
        var settings = new AppSettings();
        Assert.True(settings.SetProviderVisible(UsageProvider.Claude, false));
        var changes = 0;
        settings.PropertyChanged += (_, _) => changes++;

        Assert.False(settings.SetProviderVisible(UsageProvider.Codex, false));

        Assert.Equal(UsageProvider.Codex, settings.OnlyVisibleProvider);
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData("{\"schemaVersion\":3,\"claudeCloudEnabled\":false}", false)]
    [InlineData("{\"schemaVersion\":3,\"claudeCloudEnabled\":true}", true)]
    [InlineData("{\"schemaVersion\":3}", true)]
    public void TheOldClaudeSwitchBecomesVisibilityAndIsNotWrittenAgain(string json, bool claudeVisible)
    {
        var directory = Directory.CreateTempSubdirectory("claudeusage-settings-visibility-");
        try
        {
            var path = Path.Combine(directory.FullName, "settings.json");
            File.WriteAllText(path, json);

            var settings = SettingsStore.Load(path, DateTimeOffset.UtcNow);

            Assert.Equal(claudeVisible, settings.ClaudeVisible);
            Assert.True(settings.CodexVisible);
            Assert.False(settings.GeminiVisible);
            Assert.True(SettingsStore.Save(settings, path, DateTimeOffset.UtcNow));
            Assert.DoesNotContain("claudeCloudEnabled", File.ReadAllText(path), StringComparison.Ordinal);
            Assert.Equal(claudeVisible, SettingsStore.Load(path, DateTimeOffset.UtcNow).ClaudeVisible);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AFileThatHidesEverythingShowsTheDefaultServicesAgain()
    {
        var directory = Directory.CreateTempSubdirectory("claudeusage-settings-hidden-");
        try
        {
            var path = Path.Combine(directory.FullName, "settings.json");
            File.WriteAllText(
                path,
                "{\"schemaVersion\":4,\"claudeVisible\":false,\"codexVisible\":false,\"geminiVisible\":false}");

            var settings = SettingsStore.Load(path, DateTimeOffset.UtcNow);

            Assert.Equal([UsageProvider.Claude, UsageProvider.Codex], settings.VisibleProviders);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
