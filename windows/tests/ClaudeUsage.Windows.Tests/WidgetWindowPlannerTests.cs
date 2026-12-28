using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class WidgetWindowPlannerTests
{
    [Theory]
    [InlineData(WidgetLayoutMode.Stacked)]
    [InlineData(WidgetLayoutMode.Horizontal)]
    [InlineData(WidgetLayoutMode.Paged)]
    public void OtherLayoutsHaveOneCombinedWindow(WidgetLayoutMode layout)
    {
        var settings = Create(layout, claude: true, codex: true, gemini: true);

        Assert.Equal([WidgetPanelKind.Combined], WidgetWindowPlanner.Kinds(settings));
    }

    [Fact]
    public void SeparateGivesEveryVisibleServiceItsOwnWindow()
    {
        Assert.Equal(
            [WidgetPanelKind.Claude, WidgetPanelKind.Codex, WidgetPanelKind.Gemini],
            WidgetWindowPlanner.Kinds(Create(WidgetLayoutMode.Separate, claude: true, codex: true, gemini: true)));
        Assert.Equal(
            [WidgetPanelKind.Claude, WidgetPanelKind.Gemini],
            WidgetWindowPlanner.Kinds(Create(WidgetLayoutMode.Separate, claude: true, codex: false, gemini: true)));
    }

    [Fact]
    public void ASingleVisibleServiceUsesTheCombinedWindowEvenWhenSeparate()
    {
        var settings = Create(WidgetLayoutMode.Separate, claude: false, codex: true, gemini: false);

        Assert.Equal([WidgetPanelKind.Combined], WidgetWindowPlanner.Kinds(settings));
    }

    [Fact]
    public void ServicesWithoutASeparateWidgetAreLeftOut()
    {
        var settings = Create(WidgetLayoutMode.Separate, claude: true, codex: true, gemini: true);
        settings.SeparateCodexWidgetEnabled = false;

        Assert.Equal(
            [WidgetPanelKind.Claude, WidgetPanelKind.Gemini],
            WidgetWindowPlanner.Kinds(settings));
    }

    [Fact]
    public void SeparateWithoutAnyEnabledWidgetFallsBackToTheCombinedWindow()
    {
        var settings = Create(WidgetLayoutMode.Separate, claude: true, codex: true, gemini: false);
        settings.SeparateClaudeWidgetEnabled = false;
        settings.SeparateCodexWidgetEnabled = false;

        Assert.Equal([WidgetPanelKind.Combined], WidgetWindowPlanner.Kinds(settings));
    }

    private static AppSettings Create(WidgetLayoutMode layout, bool claude, bool codex, bool gemini)
    {
        // The last visible service cannot be switched off, so the wanted ones are switched on first.
        var settings = new AppSettings { WidgetLayout = layout };
        foreach (var isVisible in new[] { true, false })
        {
            settings.ClaudeVisible = claude == isVisible ? isVisible : settings.ClaudeVisible;
            settings.CodexVisible = codex == isVisible ? isVisible : settings.CodexVisible;
            settings.GeminiVisible = gemini == isVisible ? isVisible : settings.GeminiVisible;
        }

        return settings;
    }
}
