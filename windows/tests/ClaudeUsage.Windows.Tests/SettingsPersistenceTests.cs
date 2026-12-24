using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class SettingsPersistenceTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    private string SettingsPath => _folder.PathOf("settings.json");

    public static TheoryData<string> UnusableEnumValues => new()
    {
        "\"neon\"",
        "\"\"",
        "\"1\"",
        "\"daangn, toss\"",
        "1",
        "null",
        "true",
        "{\"name\":[\"toss\"]}",
        "[\"toss\",[1]]",
    };

    public void Dispose() => _folder.Dispose();

    [Theory]
    [MemberData(nameof(UnusableEnumValues))]
    public void AnUnusableEnumValueResetsOnlyThatSetting(string value)
    {
        string[] enumProperties =
        [
            "theme", "appearance", "language", "widgetLayout",
            "selectedCompanion", "companionSensitivity", "companionAnimationMode",
        ];
        foreach (var unusable in enumProperties)
        {
            File.WriteAllText(SettingsPath, CustomizedFile(unusable, value));

            var settings = SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch);

            AssertCustomizedExcept(unusable, settings);
            Assert.True(File.Exists(SettingsPath), $"{unusable} caused a quarantine");
        }
    }

    [Fact]
    public void AnUnknownValueInALargeFileIsAlsoReplaced()
    {
        var padding = string.Join(',', Enumerable.Range(0, 20_000));
        File.WriteAllText(
            SettingsPath,
            $"{{\"unknown\":[{padding}],\"theme\":[{padding}],\"startWithWindows\":true}}");

        var settings = SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch);

        Assert.Equal(ThemeKind.Daangn, settings.Theme);
        Assert.True(settings.StartWithWindows);
    }

    [Theory]
    [InlineData("{\"theme\":\"toss\"")]
    [InlineData("{\"theme\":}")]
    [InlineData("[]")]
    public void MalformedJsonIsStillQuarantined(string content)
    {
        File.WriteAllText(SettingsPath, content);

        var settings = SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch);

        Assert.Equal(ThemeKind.Daangn, settings.Theme);
        Assert.False(File.Exists(SettingsPath));
        Assert.Single(Directory.GetFiles(_folder.FullName, "settings.corrupt-*.json"));
    }

    [Fact]
    public void AnUnknownValueIsReplacedInTheFileByTheNextSave()
    {
        File.WriteAllText(SettingsPath, "{\"theme\":\"neon\",\"language\":\"korean\"}");

        var settings = Reload(SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch));

        Assert.Equal(ThemeKind.Daangn, settings.Theme);
        Assert.Equal("daangn", Stored("theme"));
        Assert.Equal("korean", Stored("language"));
    }

    [Theory]
    [InlineData(ThemeKind.Daangn, "daangn", true)]
    [InlineData(ThemeKind.Toss, "toss", true)]
    [InlineData(ThemeKind.Hybrid, "hybrid", true)]
    [InlineData(ThemeKind.Donut, "donut", false)]
    [InlineData(ThemeKind.Halo, "halo", false)]
    [InlineData(ThemeKind.Aura, "aura", false)]
    public void ThemeNamesAreStableAndSurviveAReload(ThemeKind theme, string name, bool isLegacy)
    {
        var settings = Reload(new AppSettings { Theme = theme });

        Assert.Equal(theme, settings.Theme);
        Assert.Equal(name, Stored("theme"));
        Assert.Equal(isLegacy, theme.IsLegacy());
    }

    [Fact]
    public void ThemesKeepTheMacOrder() => Assert.Equal(
        [ThemeKind.Daangn, ThemeKind.Toss, ThemeKind.Hybrid, ThemeKind.Donut, ThemeKind.Halo, ThemeKind.Aura],
        Enum.GetValues<ThemeKind>());

    [Fact]
    public void TheCompanionDefaultsToMimoAndSurvivesAReload()
    {
        Assert.Equal(CompanionKind.Mimo, new AppSettings().SelectedCompanion);

        Assert.Equal(
            CompanionKind.Pico,
            Reload(new AppSettings { SelectedCompanion = CompanionKind.Pico }).SelectedCompanion);
        Assert.Equal(
            CompanionKind.Codex,
            Reload(new AppSettings { SelectedCompanion = CompanionKind.Codex }).SelectedCompanion);
        Assert.Equal("codex", Stored("selectedCompanion"));
    }

    [Fact]
    public void AlertAndUpdateChoicesSurviveAReload()
    {
        var lastAttempt = new DateTimeOffset(2026, 7, 28, 9, 30, 0, TimeSpan.Zero);

        var settings = Reload(new AppSettings
        {
            UsageAlertsEnabled = true,
            ResetAlertsEnabled = true,
            ConnectionAlertsEnabled = true,
            AutomaticUpdateChecks = true,
            UpdateLastAttempt = lastAttempt,
            UpdatePromptedVersion = "windows-v1.9.0",
            WidgetBreakdownPinned = true,
            SeparateGeminiWidgetEnabled = false,
            GeminiVisible = true,
            WidgetPositions = new Dictionary<string, WidgetWindowPosition>
            {
                [WidgetPositionKeys.Gemini] = new() { Left = 12, Top = 34 },
            },
        });

        Assert.True(settings.UsageAlertsEnabled);
        Assert.True(settings.ResetAlertsEnabled);
        Assert.True(settings.ConnectionAlertsEnabled);
        Assert.True(settings.AutomaticUpdateChecks);
        Assert.Equal(lastAttempt, settings.UpdateLastAttempt);
        Assert.Equal("windows-v1.9.0", settings.UpdatePromptedVersion);
        Assert.True(settings.WidgetBreakdownPinned);
        Assert.False(settings.SeparateGeminiWidgetEnabled);
        Assert.True(settings.GeminiVisible);
        Assert.Equal(34, settings.WidgetPositions["gemini"].Top);
    }

    [Theory]
    [InlineData(false, false, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, false, true, false)]
    public void ClaudeReturnsWhenNeitherSeparateWidgetIsOn(
        bool storedClaude,
        bool storedCodex,
        bool claude,
        bool codex)
    {
        File.WriteAllText(
            SettingsPath,
            new JsonObject
            {
                ["separateClaudeWidgetEnabled"] = storedClaude,
                ["separateCodexWidgetEnabled"] = storedCodex,
            }.ToJsonString());

        var settings = SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch);

        Assert.Equal(claude, settings.SeparateClaudeWidgetEnabled);
        Assert.Equal(codex, settings.SeparateCodexWidgetEnabled);
        Assert.True(settings.SeparateGeminiWidgetEnabled);
    }

    [Fact]
    public void SavingLeavesOnlyTheGeminiWidgetOnWhenTheUserChoseThat()
    {
        var settings = new AppSettings
        {
            GeminiVisible = true,
            WidgetLayout = WidgetLayoutMode.Separate,
            SeparateClaudeWidgetEnabled = false,
            SeparateCodexWidgetEnabled = false,
        };

        Assert.True(SettingsStore.Save(settings, SettingsPath, DateTimeOffset.UnixEpoch));

        Assert.False(settings.SeparateClaudeWidgetEnabled);
        Assert.False(settings.SeparateCodexWidgetEnabled);
        Assert.True(settings.SeparateGeminiWidgetEnabled);
    }

    [Fact]
    public void SavingDoesNotAnnounceAnyChange()
    {
        var settings = new AppSettings { Theme = ThemeKind.Aura };
        settings.WidgetPositions[WidgetPositionKeys.Combined] = new WidgetWindowPosition { Left = 1, Top = 2 };
        var changes = new List<string?>();
        settings.PropertyChanged += (_, change) => changes.Add(change.PropertyName);

        Assert.True(SettingsStore.Save(settings, SettingsPath, DateTimeOffset.UnixEpoch));

        Assert.Empty(changes);
    }

    [Theory]
    [InlineData("{\"widgetPositions\":{\"COMBINED\":{\"left\":7,\"top\":8}}}", 7)]
    [InlineData("{\"widgetPositions\":null}", null)]
    public void WidgetPositionsIgnoreTheCaseOfTheirNames(string json, int? left)
    {
        File.WriteAllText(SettingsPath, json);

        var positions = SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch).WidgetPositions;

        Assert.Equal(left, positions.GetValueOrDefault(WidgetPositionKeys.Combined)?.Left);
    }

    private static string CustomizedFile(string unusableProperty, string value)
    {
        var file = new JsonObject
        {
            ["schemaVersion"] = 4,
            ["theme"] = "toss",
            ["appearance"] = "dark",
            ["language"] = "korean",
            ["widgetLayout"] = "paged",
            ["selectedCompanion"] = "kumo",
            ["companionSensitivity"] = "relaxed",
            ["companionAnimationMode"] = "still",
            ["usageAlertsEnabled"] = true,
        };
        file[unusableProperty] = JsonNode.Parse(value);
        return file.ToJsonString();
    }

    private static void AssertCustomizedExcept(string reset, AppSettings settings)
    {
        var defaults = new AppSettings();
        Assert.True(settings.UsageAlertsEnabled);
        Assert.Equal(reset == "theme" ? defaults.Theme : ThemeKind.Toss, settings.Theme);
        Assert.Equal(reset == "appearance" ? defaults.Appearance : AppearanceMode.Dark, settings.Appearance);
        Assert.Equal(reset == "language" ? defaults.Language : AppLanguage.Korean, settings.Language);
        Assert.Equal(reset == "widgetLayout" ? defaults.WidgetLayout : WidgetLayoutMode.Paged, settings.WidgetLayout);
        Assert.Equal(
            reset == "selectedCompanion" ? defaults.SelectedCompanion : CompanionKind.Kumo,
            settings.SelectedCompanion);
        Assert.Equal(
            reset == "companionSensitivity" ? defaults.CompanionSensitivity : MimoSensitivity.Relaxed,
            settings.CompanionSensitivity);
        Assert.Equal(
            reset == "companionAnimationMode" ? defaults.CompanionAnimationMode : MimoAnimationMode.Still,
            settings.CompanionAnimationMode);
    }

    private AppSettings Reload(AppSettings settings)
    {
        Assert.True(SettingsStore.Save(settings, SettingsPath, DateTimeOffset.UnixEpoch));
        return SettingsStore.Load(SettingsPath, DateTimeOffset.UnixEpoch);
    }

    private string? Stored(string property)
    {
        using var file = JsonDocument.Parse(File.ReadAllBytes(SettingsPath));
        return file.RootElement.GetProperty(property).GetString();
    }
}
