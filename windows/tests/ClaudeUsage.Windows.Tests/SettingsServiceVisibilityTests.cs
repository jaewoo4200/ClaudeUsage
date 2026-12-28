using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Which services are on, and what the settings window offers because of it.</summary>
public sealed class SettingsServiceVisibilityTests
{
    [Fact]
    public void AServiceIsSwitchedWithItsChip() => Run((fixture, host) =>
    {
        var chips = Chips(host);
        Assert.Equal(["Claude", "Codex", "Gemini"], chips.Select(AutomationProperties.GetName));

        var before = fixture.Settings.IsProviderVisible(UsageProvider.Gemini);
        host.Toggle(chips[2]);

        Assert.Equal(!before, fixture.Settings.IsProviderVisible(UsageProvider.Gemini));
        Assert.Equal(!before, chips[2].IsChecked);
        Assert.Equal(before ? "Hidden" : "Shown", AutomationProperties.GetItemStatus(chips[2]));
    });

    [Fact]
    public void TheLastServiceIsLockedAndSaysWhy() => Run((fixture, host) =>
    {
        ShowOnly(fixture.Settings, UsageProvider.Codex);
        host.Settle();
        var codex = Chips(host)[1];
        var help = L10n.T("services_last_one_help", AppLanguage.English);
        Assert.Equal(help, codex.ToolTip);
        Assert.Equal(help, AutomationProperties.GetHelpText(codex));
        Assert.True(codex.IsEnabled);
        Assert.Equal(Visibility.Visible, Mark(codex, "LockMark").Visibility);

        Assert.Equal(ToggleState.On, host.Toggle(codex));

        Assert.True(fixture.Settings.CodexVisible);
        Assert.True(codex.IsChecked);
        host.Toggle(Chips(host)[0]);
        Assert.Null(codex.ToolTip);
        Assert.Equal(Visibility.Collapsed, Mark(codex, "LockMark").Visibility);
        Assert.Equal(Visibility.Visible, Mark(codex, "OnMark").Visibility);
    });

    [Theory]
    [InlineData(UsageProvider.Claude, true, false)]
    [InlineData(UsageProvider.Codex, false, true)]
    [InlineData(UsageProvider.Gemini, false, false)]
    public void ASingleServiceLeavesOnlyItsOwnWidgetOptions(UsageProvider provider, bool hasPin, bool hasSpark) =>
        Run((fixture, host) =>
        {
            fixture.Settings.WidgetLayout = WidgetLayoutMode.Separate;
            ShowOnly(fixture.Settings, provider);
            host.Settle();

            Assert.False(IsOpen(host, "LayoutChoice"));
            Assert.False(IsOpen(host, "SeparateWidgetChoice"));
            Assert.Equal(hasPin, IsOpen(host, "BreakdownPinRow"));
            Assert.Equal(hasSpark, IsOpen(host, "SparkRow"));
            Assert.Equal(
                L10n.T("widget_single_service_desc", AppLanguage.English),
                host.Window.ViewModel.Widget.LayoutDescription);
        });

    [Fact]
    public void TheSplitLayoutOffersAWidgetPerVisibleService() => Run((fixture, host) =>
    {
        fixture.Settings.SetProviderVisible(UsageProvider.Gemini, true);
        fixture.Settings.SetProviderVisible(UsageProvider.Codex, false);
        host.Settle();
        Assert.True(IsOpen(host, "LayoutChoice"));
        Assert.False(IsOpen(host, "SeparateWidgetChoice"));

        host.Find<ListBox>("WidgetLayoutPicker").SelectedValue = WidgetLayoutMode.Separate;
        host.Settle();

        Assert.True(IsOpen(host, "SeparateWidgetChoice"));
        Assert.Equal(
            [L10n.T("show_claude_widget", AppLanguage.English), "Gemini"],
            WidgetSwitches(host).Select(AutomationProperties.GetName));
    });

    [Fact]
    public void TheLastSeparateWidgetCannotBeSwitchedOff() => Run((fixture, host) =>
    {
        fixture.Settings.SetProviderVisible(UsageProvider.Gemini, false);
        fixture.Settings.WidgetLayout = WidgetLayoutMode.Separate;
        host.Settle();
        var switches = WidgetSwitches(host);
        Assert.All(switches, item => Assert.True(item.IsEnabled));

        host.Toggle(switches[0]);

        Assert.False(fixture.Settings.SeparateClaudeWidgetEnabled);
        Assert.True(switches[0].IsEnabled);
        Assert.False(switches[1].IsEnabled);

        // A hidden service does not count, even when its widget is on.
        fixture.Settings.SeparateGeminiWidgetEnabled = true;
        host.Settle();
        Assert.False(switches[1].IsEnabled);
    });

    [Fact]
    public void AccountsOfHiddenServicesAreMarked() => Run((fixture, host) =>
    {
        Assert.False(host.Find<ContentControl>("ClaudeHiddenTag").IsVisible);
        Assert.False(host.Find<ContentControl>("CodexHiddenTag").IsVisible);

        fixture.Settings.SetProviderVisible(UsageProvider.Claude, false);
        host.Settle();

        Assert.True(host.Find<ContentControl>("ClaudeHiddenTag").IsVisible);
        Assert.False(host.Find<ContentControl>("CodexHiddenTag").IsVisible);
    });

    private static void Run(Action<SurfaceFixture, SettingsWindowHost> body) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture, fullHeight: true);
        body(fixture, host);
    });

    private static void ShowOnly(AppSettings settings, UsageProvider only)
    {
        settings.SetProviderVisible(only, true);
        foreach (var provider in Enum.GetValues<UsageProvider>().Where(provider => provider != only))
        {
            settings.SetProviderVisible(provider, false);
        }
    }

    private static ToggleButton[] Chips(SettingsWindowHost host) =>
        [.. WpfTestHost.Descendants<ToggleButton>(host.Find<ItemsControl>("ServiceChips"))];

    private static SettingsSwitch[] WidgetSwitches(SettingsWindowHost host) =>
        [.. WpfTestHost.Descendants<SettingsSwitch>(host.Find<ItemsControl>("SeparateWidgetList"))
            .Where(item => item.IsVisible)];

    private static FrameworkElement Mark(ToggleButton chip, string name) =>
        Assert.Single(WpfTestHost.Descendants<FrameworkElement>(chip), part => part.Name == name);

    /// <summary>Waits for the short movement of the card, if Windows animations are on.</summary>
    private static bool IsOpen(SettingsWindowHost host, string name)
    {
        var part = host.Find<SettingsReveal>(name);
        var limit = DateTime.UtcNow.AddSeconds(5);
        while (part.IsVisible != part.IsOpen && DateTime.UtcNow < limit)
        {
            Thread.Sleep(10);
            host.Settle();
        }

        Assert.Equal(part.IsOpen, part.IsVisible);
        return part.IsOpen;
    }
}
