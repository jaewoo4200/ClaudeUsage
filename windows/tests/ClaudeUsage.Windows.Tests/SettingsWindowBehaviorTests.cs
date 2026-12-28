using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>What the settings window does with the settings, in both directions.</summary>
public sealed class SettingsWindowBehaviorTests
{
    [Fact]
    public void ChoicesAreWrittenIntoTheSettingsAndSaved() => Run((fixture, host) =>
    {
        host.Find<ListBox>("ThemeList").SelectedIndex = 4;
        host.Find<ListBox>("AppearanceList").SelectedIndex = 2;
        host.Find<ListBox>("WidgetLayoutPicker").SelectedIndex = 1;
        host.Find<ListBox>("CompanionSelectorGrid").SelectedIndex = 3;
        host.Find<ListBox>("SensitivityPicker").SelectedIndex = 0;
        host.Find<ListBox>("AnimationPicker").SelectedIndex = 2;

        var settings = fixture.Settings;
        Assert.Equal((ThemeKind.Halo, AppearanceMode.Dark), (settings.Theme, settings.Appearance));
        Assert.Equal(WidgetLayoutMode.Horizontal, settings.WidgetLayout);
        Assert.Equal(CompanionKind.Dot, settings.SelectedCompanion);
        Assert.Equal(MimoSensitivity.Responsive, settings.CompanionSensitivity);
        Assert.Equal(MimoAnimationMode.Still, settings.CompanionAnimationMode);
        host.Settle();
        Assert.True(fixture.Saves > 0);
    });

    [Fact]
    public void ChangesMadeElsewhereShowAtOnce() => Run((fixture, host) =>
    {
        var settings = fixture.Settings;

        settings.Theme = ThemeKind.Aura;
        settings.Appearance = AppearanceMode.Light;
        settings.WidgetLayout = WidgetLayoutMode.Paged;
        settings.SelectedCompanion = CompanionKind.Bori;
        settings.CompanionSensitivity = MimoSensitivity.Relaxed;
        host.Settle();

        Assert.Equal(ThemeKind.Aura, host.Find<ListBox>("ThemeList").SelectedValue);
        Assert.Equal(AppearanceMode.Light, host.Find<ListBox>("AppearanceList").SelectedValue);
        Assert.Equal(WidgetLayoutMode.Paged, host.Find<ListBox>("WidgetLayoutPicker").SelectedValue);
        Assert.Equal(CompanionKind.Bori, host.Find<ListBox>("CompanionSelectorGrid").SelectedValue);
        Assert.Equal(CompanionKind.Bori, host.Find<SettingsCompanionPreview>("CompanionPreview").Companion);
        Assert.Equal(
            L10n.T("companion_bori_desc", AppLanguage.English),
            host.Find<TextBlock>("SelectedCompanionDescriptionText").Text);
        Assert.Equal(MimoSensitivity.Relaxed, host.Find<ListBox>("SensitivityPicker").SelectedValue);
    });

    [Theory]
    [InlineData("AlwaysOnTopSwitch", nameof(AppSettings.WidgetAlwaysOnTop))]
    [InlineData("BreakdownPinSwitch", nameof(AppSettings.WidgetBreakdownPinned))]
    [InlineData("SparkSwitch", nameof(AppSettings.ShowCodexSpark))]
    [InlineData("CompanionSwitch", nameof(AppSettings.CompanionEnabled))]
    [InlineData("HistorySwitch", nameof(AppSettings.UsageHistoryEnabled))]
    [InlineData("UsageAlertsSwitch", nameof(AppSettings.UsageAlertsEnabled))]
    [InlineData("ResetAlertsSwitch", nameof(AppSettings.ResetAlertsEnabled))]
    [InlineData("ConnectionAlertsSwitch", nameof(AppSettings.ConnectionAlertsEnabled))]
    [InlineData("AutomaticUpdatesSwitch", nameof(AppSettings.AutomaticUpdateChecks))]
    [InlineData("StartWithWindowsSwitch", nameof(AppSettings.StartWithWindows))]
    [InlineData("ShowWidgetSwitch", nameof(AppSettings.FloatingWidgetVisible))]
    [InlineData("ReducedMotionSwitch", nameof(AppSettings.ReducedMotion))]
    public void EverySwitchAndItsSettingFollowEachOther(string name, string property) => Run((fixture, host) =>
    {
        var setting = typeof(AppSettings).GetProperty(property)!;
        var control = host.Find<SettingsSwitch>(name);
        var before = (bool)setting.GetValue(fixture.Settings)!;
        Assert.Equal(before, control.IsChecked);
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)));

        var state = host.Toggle(control);
        Assert.Equal(before ? ToggleState.Off : ToggleState.On, state);
        Assert.Equal(!before, setting.GetValue(fixture.Settings));

        setting.SetValue(fixture.Settings, before);
        host.Settle();
        Assert.Equal(before, control.IsChecked);
    });

    [Fact]
    public void ASettingThatIsSetBackMovesItsSwitchBack() => Run((fixture, host) =>
    {
        // The app does this when Windows refuses the startup entry.
        fixture.Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppSettings.StartWithWindows) && fixture.Settings.StartWithWindows)
            {
                fixture.Settings.StartWithWindows = false;
            }
        };

        var state = host.Toggle(host.Find<SettingsSwitch>("StartWithWindowsSwitch"));

        Assert.Equal(ToggleState.Off, state);
        Assert.False(fixture.Settings.StartWithWindows);
    });

    [Fact]
    public void SwitchingTheLanguageKeepsThePageWhereItIs() => Run((fixture, host) =>
    {
        host.Scroll.ScrollToVerticalOffset(700);
        host.Settle();
        var themes = host.Find<ListBox>("ThemeList");
        var firstTheme = themes.ItemContainerGenerator.ContainerFromIndex(0);

        host.Find<ListBox>("LanguageList").SelectedValue = AppLanguage.Korean;
        host.Settle();

        Assert.Equal(AppLanguage.Korean, fixture.Settings.Language);
        Assert.Equal(700, host.Scroll.VerticalOffset);
        Assert.Same(firstTheme, themes.ItemContainerGenerator.ContainerFromIndex(0));
        Assert.Equal(ThemeKind.Daangn, themes.SelectedValue);
        Assert.Equal(L10n.T("theme_daangn", AppLanguage.Korean), AutomationProperties.GetName(firstTheme));
        Assert.EndsWith("설정", host.Find<TextBlock>("HeaderVersion").Text, StringComparison.Ordinal);
        Assert.Contains(
            WpfTestHost.Descendants<SettingsSectionHeader>(host.Window),
            header => header.Text == L10n.T("section_companion", AppLanguage.Korean));
        Assert.All(
            WpfTestHost.Descendants<ListBoxItem>(host.Find<ListBox>("SensitivityPicker")),
            segment => Assert.Matches("[가-힣]", AutomationProperties.GetName(segment)));
    });

    [Fact]
    public void KoreanTextsWrapBetweenWordsAndAreReadWithoutJoiners() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Language = AppLanguage.Korean });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        var row = host.Find<SettingsRow>("AnimationRow");
        var description = WpfTestHost.Descendants<TextBlock>(row).Single(text => text.Name == "DescriptionText");

        Assert.Contains('\u2060', description.Text);
        Assert.Equal(L10n.T("mimo_animation_desc", AppLanguage.Korean), AutomationProperties.GetName(description));
    });

    [Theory]
    [InlineData(AppLanguage.Korean, "집중 50% · 속도 14%p/h")]
    [InlineData(AppLanguage.English, "Focus 50% · pace 14%p/h")]
    public void TheUnitOfTheSensitivityStaysTogetherAndIsReadWithoutJoiners(
        AppLanguage language,
        string plain) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Language = language });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        var row = host.Find<SettingsRow>("SensitivityRow");
        var description = WpfTestHost.Descendants<TextBlock>(row).Single(text => text.Name == "DescriptionText");

        Assert.EndsWith("%\u2060p/\u2060h", description.Text, StringComparison.Ordinal);
        Assert.Equal(plain, AutomationProperties.GetName(description));
        Assert.Equal(plain, AutomationProperties.GetHelpText(host.Find<ListBox>("SensitivityPicker")));
    });

    [Fact]
    public void TheMouseWheelOverAListMovesThePage() => Run((_, host) =>
    {
        foreach (var name in new[] { "ThemeList", "WidgetLayoutPicker", "CompanionSelectorGrid" })
        {
            host.Scroll.ScrollToTop();
            host.Settle();
            host.Find<ListBox>(name).RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
            });
            host.Settle();
            Assert.True(host.Scroll.VerticalOffset > 0, $"{name} keeps the wheel.");
        }
    });

    [Fact]
    public void TheHistoryButtonsAskTheApp() => Run((fixture, host) =>
    {
        var clear = host.Find<Button>("ClearHistoryButton");
        Assert.False(clear.IsEnabled);

        fixture.History.Record(
            new UsageHistorySnapshot(claudeFiveHour: 10, claudeWeekly: 20),
            new DateTimeOffset(2026, 7, 28, 9, 0, 0, TimeSpan.Zero));
        host.Settle();
        Assert.True(clear.IsEnabled);

        host.Press("OpenHistoryButton");
        host.Press("ClearHistoryButton");
        Assert.Equal([nameof(IAppActions.OpenHistory), nameof(IAppActions.ClearHistory)], fixture.Actions.Calls);
    });

    [Fact]
    public void AHistoryChangeFromAnotherThreadReachesTheButton() => Run((fixture, host) =>
    {
        var writer = Task.Run(() => fixture.History.Record(
            new UsageHistorySnapshot(claudeFiveHour: 10, claudeWeekly: 20),
            new DateTimeOffset(2026, 7, 28, 9, 0, 0, TimeSpan.Zero)));
        Assert.True(writer.Wait(TimeSpan.FromSeconds(10)));
        host.Settle();

        Assert.True(host.Find<Button>("ClearHistoryButton").IsEnabled);
    });

    [Fact]
    public void ConnectedAccountsShowTheirPlanAndAction() => Run((fixture, host) =>
    {
        Assert.Equal("Visual QA", host.Find<TextBlock>("ClaudeAccountName").Text);
        Assert.Equal(
            [
                fixture.Store.PlanDisplayName(UsageProvider.Claude),
                fixture.Store.PlanDisplayName(UsageProvider.Codex),
                fixture.Store.PlanDisplayName(UsageProvider.Gemini),
            ],
            Badges(host));
        Assert.False(host.Find<TextBlock>("ClaudeStatusText").IsVisible);
        Assert.False(host.Find<TextBlock>("CodexStatusText").IsVisible);

        host.Press("ClaudeSignOutButton");
        host.Press("OpenCodexUsageButton");
        Assert.Equal([nameof(IAppActions.DisconnectClaude), nameof(IAppActions.OpenCodexUsagePage)], fixture.Actions.Calls);

        fixture.Settings.Theme = ThemeKind.Hybrid;
        host.Settle();
        Assert.Equal(
            [
                fixture.Store.PlanCompactName(UsageProvider.Claude),
                fixture.Store.PlanCompactName(UsageProvider.Codex),
                fixture.Store.PlanCompactName(UsageProvider.Gemini),
            ],
            Badges(host));
    });

    [Fact]
    public void AccountsThatAreNotConnectedSayWhatToDo() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(hasReadings: false);
        using var host = new SettingsWindowHost(fixture);
        var claude = host.Find<TextBlock>("ClaudeStatusText");
        var codex = host.Find<TextBlock>("CodexStatusText");

        Assert.Equal("Claude", host.Find<TextBlock>("ClaudeAccountName").Text);
        Assert.Equal(L10n.T("login_required", AppLanguage.English), claude.Text);
        Assert.False(host.Find<Button>("ClaudeSignOutButton").IsVisible);

        fixture.Store.Codex = ProviderState<OpenAIUsageData>.Loading;
        host.Settle();
        Assert.Equal(L10n.T("loading", AppLanguage.English), codex.Text);

        fixture.Store.Codex = ProviderState<OpenAIUsageData>.Unavailable;
        host.Settle();
        Assert.Equal(L10n.T("openai_not_connected", AppLanguage.English), codex.Text);

        fixture.Store.Codex = ProviderState<OpenAIUsageData>.Failed(new LocalizedMessage("load_failed"));
        host.Settle();
        Assert.Equal(fixture.Store.ErrorTextOf(UsageProvider.Codex), codex.Text);
        Assert.True(codex.IsVisible);
    });

    [Fact]
    public void AFailedSaveIsShownAboveThePageUntilASaveWorks() => Run((fixture, host) =>
    {
        var text = host.Find<TextBlock>("SaveErrorText");
        Assert.False(host.Find<Border>("SaveErrorBanner").IsVisible);
        Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(text));
        Assert.Empty(text.Text);

        fixture.CanSave = false;
        fixture.Settings.ReducedMotion = true;
        host.Settle();
        Assert.True(host.Find<Border>("SaveErrorBanner").IsVisible);
        Assert.StartsWith("Settings couldn't be saved.", text.Text, StringComparison.Ordinal);

        fixture.CanSave = true;
        fixture.Settings.ReducedMotion = false;
        host.Settle();
        Assert.False(host.Find<Border>("SaveErrorBanner").IsVisible);
        Assert.Empty(text.Text);
    });

    [Fact]
    public void EveryControlHasANameAndShowsTheKeyboardFocus() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings
        {
            Language = AppLanguage.English,
            WidgetLayout = WidgetLayoutMode.Separate,
        });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        var controls = WpfTestHost.Descendants<Control>(host.Window)
            .Where(control => control is { Focusable: true, IsVisible: true })
            .ToArray();

        Assert.True(controls.Length > 40, $"Only {controls.Length} controls were found.");
        Assert.All(controls, control => Assert.False(
            string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)),
            $"{control.GetType().Name} {control.Name} has no name."));
        Assert.All(
            controls.Where(control => control is not ListBox && !IsInGeminiRow(control)),
            control => Assert.Contains(control.FocusVisualStyle, FocusFrames(host)));
    });

    [Fact]
    public void ListsOfferTheirChoicesToScreenReaders() => Run((fixture, host) =>
    {
        var themes = UIElementAutomationPeer.CreatePeerForElement(host.Find<ListBox>("ThemeList"));
        var items = themes.GetChildren();
        Assert.Equal(6, items.Count);
        Assert.Equal(L10n.T("theme_toss", AppLanguage.English), items[1].GetName());
        Assert.Equal(L10n.T("theme_toss_sub", AppLanguage.English), items[1].GetHelpText());

        Assert.IsAssignableFrom<ISelectionItemProvider>(items[1].GetPattern(PatternInterface.SelectionItem)).Select();

        Assert.Equal(ThemeKind.Toss, fixture.Settings.Theme);
    });

    [Fact]
    public void AContrastThemeFramesWhatOtherwiseOnlyAColourSeparates() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture, highContrast: true, fullHeight: true);

        Assert.Equal(new Thickness(1), host.Find<Border>("WidgetLayoutCard").BorderThickness);
        var control = host.Find<SettingsSwitch>("BreakdownPinSwitch");
        Assert.False(control.IsChecked);
        var parts = WpfTestHost.Descendants<SettingsPill>(control).ToDictionary(part => part.Name);
        Assert.Equal(new Thickness(1), parts["Frame"].BorderThickness);
        Assert.Equal(SystemColors.WindowTextColor, ((SolidColorBrush)parts["PART_Thumb"].Background).Color);
        var frame = WpfTestHost.Descendants<Border>(host.Find<ListBox>("WidgetLayoutPicker"))
            .Single(border => border.Name == "Frame");
        Assert.Equal(new Thickness(1), frame.BorderThickness);

        var gemini = ConnectRendering.ById<Button>(host.Window, "gemini-account-connect");
        Assert.Equal(SystemColors.WindowColor, ((SolidColorBrush)gemini.Background).Color);
        var face = Face(gemini);
        Assert.Equal(new Thickness(1), face.BorderThickness);
        Assert.Equal(SystemColors.WindowTextColor, ((SolidColorBrush)face.BorderBrush).Color);
    });

    [Fact]
    public void TheGeminiButtonGetsItsFrameWithoutGrowing() => Run((_, host) =>
    {
        var gemini = ConnectRendering.ById<Button>(host.Window, "gemini-account-connect");
        Assert.Equal(default, Face(gemini).BorderThickness);
        var size = gemini.RenderSize;

        host.UseContrastTheme(true);

        Assert.Equal(new Thickness(1), Face(gemini).BorderThickness);
        Assert.Equal(size, gemini.RenderSize);
    });

    [Fact]
    public void EscapeClosesTheWindow() => Run((_, host) =>
    {
        var closed = false;
        host.Window.Closed += (_, _) => closed = true;

        host.Window.RaiseEvent(new KeyEventArgs(
            Keyboard.PrimaryDevice, PresentationSource.FromVisual(host.Window)!, 0, Key.Escape)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
        });

        Assert.True(closed);
    });

    [Fact]
    public void AClosedWindowNoLongerListens() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        var host = new SettingsWindowHost(fixture);
        var model = host.Window.ViewModel;
        var changes = 0;
        foreach (var card in new System.ComponentModel.INotifyPropertyChanged[]
                 {
                     model, model.Widget, model.Companion, model.Notifications, model.Services, model.Accounts,
                 })
        {
            card.PropertyChanged += (_, _) => changes++;
        }

        host.Dispose();
        fixture.Settings.Theme = ThemeKind.Toss;
        fixture.Store.NotifyChanged();

        Assert.Equal(0, changes);
    });

    private static void Run(Action<SurfaceFixture, SettingsWindowHost> body) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture);
        body(fixture, host);
    });

    private static IEnumerable<string?> Badges(SettingsWindowHost host) =>
        WpfTestHost.Descendants<PlanBadge>(host.Window.AccountList).Select(badge => badge.Plan);

    private static Border Face(Button button) =>
        WpfTestHost.Descendants<Border>(button).Single(border => border.Name == "Face");

    private static bool IsInGeminiRow(DependencyObject element)
    {
        for (var parent = element; parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is GeminiAccountRow)
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<Style?> FocusFrames(SettingsWindowHost host)
    {
        // Every card has its own copy of the styles.
        string[] keys = ["SettingsButtonFocus", "SettingsSwitchFocus", "SettingsInnerFocus"];
        FrameworkElement[] owners =
        [
            host.Window, host.Window.WidgetCard, host.Window.CompanionCard, host.Window.NotificationCard,
            host.Window.ServiceRow, host.Window.AccountList, host.Window.SystemCard,
        ];
        return [.. owners.SelectMany(owner => keys.Select(key => owner.TryFindResource(key) as Style))];
    }
}
