using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Services.Tray;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class TrayLabelTests
{
    [Fact]
    public void EveryVisibleProviderGetsItsNumber()
    {
        using var store = Store(claude: 68);

        var label = TrayLabel.From(store);

        Assert.Equal("Claude 68%, Codex 20%", label.Tooltip);
        Assert.Equal(
            [
                new TrayIconContent(UsageProvider.Claude, "68", TrayTextTone.Normal, TrayTextWeight.SemiBold),
                new TrayIconContent(UsageProvider.Codex, "20", TrayTextTone.Normal, TrayTextWeight.SemiBold),
            ],
            label.Icons);
    }

    [Fact]
    public void AnAccountWithoutAFiveHourLimitShowsItsWeek()
    {
        using var store = Store(claude: null, week: 88);

        Assert.Equal("Claude 88%, Codex 20%", TrayLabel.From(store).Tooltip);
    }

    [Fact]
    public void HiddenProvidersHaveNoIconAndNoText()
    {
        using var store = Store(claude: 95);
        store.Settings.GeminiVisible = true;
        store.Settings.ClaudeVisible = false;

        var label = TrayLabel.From(store);

        Assert.Equal("Codex 20%, Gemini —", label.Tooltip);
        Assert.Equal([UsageProvider.Codex, UsageProvider.Gemini], label.Icons.Select(icon => icon.Provider));
        Assert.All(label.Icons, icon => Assert.Equal(TrayTextWeight.SemiBold, icon.Weight));
    }

    [Theory]
    [InlineData(69.6, "70", TrayTextTone.Normal, TrayTextWeight.SemiBold)]
    [InlineData(70, "70", TrayTextTone.Warning, TrayTextWeight.Bold)]
    [InlineData(89.9, "90", TrayTextTone.Warning, TrayTextWeight.Bold)]
    [InlineData(90, "90", TrayTextTone.Danger, TrayTextWeight.Heavy)]
    [InlineData(100, "100", TrayTextTone.Danger, TrayTextWeight.Heavy)]
    [InlineData(123.4, "123", TrayTextTone.Danger, TrayTextWeight.Heavy)]
    [InlineData(0, "0", TrayTextTone.Normal, TrayTextWeight.SemiBold)]
    public void AHighReadingIsColouredAndMakesTheWholeLabelBolder(
        double utilization,
        string text,
        object tone,
        object weight)
    {
        using var store = Store(claude: utilization);

        var icons = TrayLabel.From(store).Icons;

        Assert.Equal(new TrayIconContent(UsageProvider.Claude, text, (TrayTextTone)tone, (TrayTextWeight)weight), icons[0]);
        Assert.Equal(TrayTextTone.Normal, icons[1].Tone);
        Assert.Equal((TrayTextWeight)weight, icons[1].Weight);
    }

    [Theory]
    [InlineData(ProviderStatus.Loading, "…", TrayTextTone.Muted)]
    [InlineData(ProviderStatus.Error, "!", TrayTextTone.Danger)]
    [InlineData(ProviderStatus.NeedsLogin, "—", TrayTextTone.Muted)]
    public void AProviderWithoutAReadingShowsItsState(ProviderStatus status, string text, object tone)
    {
        using var store = Store(claude: 10);
        store.Claude = new ProviderState<ClaudeAccountSnapshot>(status);

        var label = TrayLabel.From(store);

        Assert.Equal((text, (TrayTextTone)tone), (label.Icons[0].Text, label.Icons[0].Tone));
        Assert.Equal($"Claude {text}, Codex 20%", label.Tooltip);
    }

    [Theory]
    [InlineData(ProviderStatus.Stale)]
    [InlineData(ProviderStatus.Reconnecting)]
    public void GeminiKeepsItsLastNumberWhileItReconnects(ProviderStatus status)
    {
        using var store = Store(claude: 10);
        store.Settings.GeminiVisible = true;
        store.Gemini = new ProviderState<GeminiUsageData>(status, UsageSamples.Gemini(fiveHour: 75));

        var gemini = TrayLabel.From(store).Icons[2];

        Assert.Equal(("75", TrayTextTone.Warning), (gemini.Text, gemini.Tone));
    }

    [Fact]
    public void TheLongestLabelFitsIntoATooltip()
    {
        using var store = Store(claude: 100);
        store.Settings.GeminiVisible = true;

        Assert.True(TrayLabel.From(store).Tooltip.Length <= TrayIconController.MaximumTooltipLength);
    }

    private static UsageStore Store(double? claude, double week = 18)
    {
        var store = new UsageStore(
            new AppSettings { Language = AppLanguage.English },
            new ManualTimeProvider(UsageSamples.Now));
        store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(claude, week));
        store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());
        return store;
    }
}
