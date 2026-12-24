using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels.Settings;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

public sealed class SettingsWindowParityTests
{
    [Fact]
    public void SettingsScrollIndicatorOverlaysWithoutReducingTheContentViewport()
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new SurfaceFixture(new AppSettings
            {
                Appearance = AppearanceMode.Light,
                Language = AppLanguage.English,
            });
            var window = new SettingsWindow(fixture.Context, fixture.SettingsServices);

            try
            {
                var surface = Assert.IsType<Grid>(window.FindName("SettingsSurface"));
                var scroll = Assert.IsType<ScrollViewer>(window.FindName("SettingsScroll"));
                surface.Measure(new Size(420, 600));
                surface.Arrange(new Rect(0, 0, 420, 600));
                surface.UpdateLayout();
                _ = scroll.ApplyTemplate();
                scroll.UpdateLayout();

                var presenter = Assert.IsType<ScrollContentPresenter>(
                    scroll.Template.FindName("PART_ScrollContentPresenter", scroll));
                var indicator = Assert.IsType<ScrollBar>(
                    scroll.Template.FindName("PART_VerticalScrollBar", scroll));

                Assert.Equal(420, scroll.ActualWidth, precision: 3);
                Assert.Equal(scroll.ActualWidth, presenter.ActualWidth, precision: 3);
                Assert.Equal(5, indicator.ActualWidth, precision: 3);
                Assert.True(
                    presenter.ActualWidth + indicator.ActualWidth > scroll.ActualWidth,
                    "The vertical indicator must overlay the viewport instead of reserving a column.");
                Assert.Equal(Visibility.Visible, indicator.Visibility);
                Assert.False(indicator.Focusable);
                Assert.False(indicator.IsTabStop);

                Assert.True(scroll.ScrollableHeight > 0);
                scroll.LineDown();
                scroll.UpdateLayout();
                Assert.True(scroll.VerticalOffset > 0);
            }
            finally
            {
                window.Close();
                ThemeResourceManager.Shutdown();
            }
        });
    }

    [Fact]
    public void SettingsOverlayIndicatorUsesTheFullSystemThumbInHighContrast() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture);
        var thumb = WpfTestHost.Descendants<Border>(host.Scroll).Single(border => border.Name == "ThumbChrome");
        Assert.Equal((3d, 0.48), (thumb.Width, thumb.Opacity));

        // The theme can change while the window is open.
        host.UseContrastTheme(true);
        Assert.Equal((5d, 1d), (thumb.Width, thumb.Opacity));

        host.UseContrastTheme(false);
        Assert.Equal((3d, 0.48), (thumb.Width, thumb.Opacity));
    });

    [Fact]
    public void TheWindowKeepsTheMacSizeAndResizePolicy() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture);

        Assert.Equal((420d, 600d), (host.Surface.ActualWidth, host.Surface.ActualHeight));
        Assert.Equal(420, WindowWorkAreaSizingBehavior.GetPreferredClientWidth(host.Window));
        Assert.Equal(600, WindowWorkAreaSizingBehavior.GetPreferredClientHeight(host.Window));
        Assert.True(WindowWorkAreaSizingBehavior.GetIsEnabled(host.Window));
        Assert.Equal(ResizeMode.CanMinimize, host.Window.ResizeMode);
        Assert.Equal(ScrollBarVisibility.Auto, host.Scroll.VerticalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Disabled, host.Scroll.HorizontalScrollBarVisibility);
        Assert.Equal(PanningMode.VerticalOnly, host.Scroll.PanningMode);
        Assert.Equal(0, host.Scroll.VerticalOffset);
    });

    [Theory]
    [InlineData(AppLanguage.Korean, "설정")]
    [InlineData(AppLanguage.English, "Settings")]
    public void TheHeaderShowsTheLogoTheProductAndTheVersion(AppLanguage language, string settingsTitle) =>
        WpfTestHost.Run(() =>
        {
            using var fixture = new SurfaceFixture(new AppSettings { Language = language });
            using var host = new SettingsWindowHost(fixture);

            Assert.Equal("Claude + Codex Usage", host.Window.Title);
            Assert.Equal("Claude + Codex Usage", host.Find<TextBlock>("HeaderTitle").Text);
            Assert.Equal($"v{AppVersion.Current} · {settingsTitle}", host.Find<TextBlock>("HeaderVersion").Text);
            var logo = host.Find<AppLogo>("HeaderLogo");
            Assert.Equal(new Point(20, 20), logo.TranslatePoint(default, host.Surface));
            Assert.Equal((40d, 40d), (logo.ActualWidth, logo.ActualHeight));
        });

    [Fact]
    public void TheSectionsStandInTheMacOrderWithTheWindowsCardLast() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        var headers = WpfTestHost.Descendants<SettingsSectionHeader>(host.Window).ToArray();

        Assert.Equal(
            [
                "section_theme", "section_appearance", "section_widget", "section_companion",
                "section_language", "section_notifications", "section_services", "section_account",
            ],
            headers.SkipLast(1).Select(header =>
                L10n.Keys.Single(key => key.StartsWith("section_", StringComparison.Ordinal)
                    && L10n.T(key, AppLanguage.English) == header.Text)));
        Assert.Equal("System", headers[^1].Text);
        Assert.All(headers, header => Assert.Equal(20, header.TranslatePoint(default, host.Surface).X));
    });

    [Fact]
    public void CardsAndRowsHaveTheMacSizes() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Language = AppLanguage.Korean });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        var themes = Items(host.Find<ListBox>("ThemeList"));
        Assert.Equal(6, themes.Length);
        Assert.All(themes, row => Assert.Equal((380d, 64d), (row.ActualWidth, row.ActualHeight)));
        Assert.Equal(72, themes[1].TranslatePoint(default, themes[0]).Y);
        Assert.All(Items(host.Find<ListBox>("AppearanceList")), tile => Assert.Equal(12 + 15 + 4 + 14 + 12, tile.ActualHeight));
        Assert.All(Items(host.Find<ListBox>("LanguageList")), tile => Assert.Equal((186d, 35d), (tile.ActualWidth, tile.ActualHeight)));
        Assert.All(
            WpfTestHost.Descendants<ToggleButton>(host.Find<ItemsControl>("ServiceChips")),
            chip => Assert.Equal(36, chip.ActualHeight));
        foreach (var card in new FrameworkElement[]
                 {
                     host.Window.WidgetCard, host.Window.CompanionCard, host.Window.NotificationCard,
                     host.Window.ServiceRow, host.Window.AccountList, host.Window.SystemCard,
                 })
        {
            Assert.Equal(380, card.ActualWidth);
            Assert.Equal(20, card.TranslatePoint(default, host.Surface).X);
        }
    });

    [Fact]
    public void SwitchesHaveTheThreeMacSizes() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings
        {
            Language = AppLanguage.English,
            WidgetLayout = WidgetLayoutMode.Separate,
        });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        AssertSwitch(host.Find<SettingsSwitch>("AlwaysOnTopSwitch"), new Size(44, 20), new Size(26, 16));
        AssertSwitch(host.Find<SettingsSwitch>("UsageAlertsSwitch"), new Size(54, 24), new Size(32, 20));
        AssertSwitch(
            WpfTestHost.Descendants<SettingsSwitch>(host.Find<ItemsControl>("SeparateWidgetList")).First(),
            new Size(36, 16),
            new Size(21, 14));
    });

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void PickersAreCenteredTextSegmentsOfTheMacHeight(AppLanguage language) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture(new AppSettings { Language = language });
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        foreach (var name in new[] { "WidgetLayoutPicker", "SensitivityPicker", "AnimationPicker" })
        {
            var picker = host.Find<ListBox>(name);
            var segments = Items(picker);
            Assert.Equal(24, picker.ActualHeight);
            Assert.All(segments, segment => Assert.True(segment.ActualWidth >= 44, $"{name} is {segment.ActualWidth} wide."));
            var left = segments[0].TranslatePoint(default, picker).X;
            var right = segments[^1].TranslatePoint(new Point(segments[^1].ActualWidth, 0), picker).X;
            Assert.InRange(left, 0, picker.ActualWidth);
            Assert.Equal(picker.ActualWidth - right, left, tolerance: 1);
            Assert.All(segments, segment => Assert.False(
                IsTrimmed(Assert.Single(WpfTestHost.Descendants<TextBlock>(segment))),
                $"{name} cuts a name off."));
        }

        Assert.Equal(176, host.Find<ListBox>("SensitivityPicker").ActualWidth);
        Assert.All(Items(host.Find<ListBox>("WidgetLayoutPicker")), segment =>
        {
            var layout = Assert.IsType<SettingsChoice<WidgetLayoutMode>>(segment.DataContext);
            Assert.False(string.IsNullOrWhiteSpace(layout.Description));
            Assert.Equal(layout.Description, segment.ToolTip);
            Assert.Equal(layout.Description, AutomationProperties.GetHelpText(segment));
        });
    });

    [Fact]
    public void CompanionSelectorMatchesTheMacSelectionAndTypography() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture, fullHeight: true);
        var accent = ((SolidColorBrush)host.Window.FindResource("AccentBrush")).Color;
        var grid = host.Find<ListBox>("CompanionSelectorGrid");
        var items = Items(grid);

        Assert.Equal(10, items.Length);
        Assert.All(items, item => Assert.Equal(40, item.ActualHeight));
        Assert.Equal(6, items[1].TranslatePoint(default, items[0]).X - items[0].ActualWidth, tolerance: 0.6);
        Assert.Equal(46, items[3].TranslatePoint(default, items[0]).Y);
        var selected = Assert.Single(items, item => item.IsSelected);
        var fill = Part<Border>(selected, "SelectionFill");
        var outline = Part<Border>(selected, "SelectionOutline");
        Assert.Equal((accent, 0.12), (((SolidColorBrush)fill.Background).Color, fill.Opacity));
        Assert.Equal(accent, ((SolidColorBrush)outline.BorderBrush).Color);
        Assert.Equal(new Thickness(0.75), outline.BorderThickness);
        Assert.Equal(new CornerRadius(6), outline.CornerRadius);
        Assert.Equal(new CornerRadius(6), fill.CornerRadius);
        Assert.All(items.Where(item => !item.IsSelected), item =>
        {
            Assert.Equal(0, Part<Border>(item, "SelectionFill").Opacity);
            Assert.Equal(new Thickness(0), Part<Border>(item, "SelectionOutline").BorderThickness);
        });

        Assert.Equal(10, host.Find<Grid>("CompanionSelectorHeader").ColumnDefinitions[1].ActualWidth);
        var chosen = host.Find<TextBlock>("SelectedCompanionDescriptionText");
        Assert.Equal(FontWeights.Medium, chosen.FontWeight);
        foreach (var text in new[]
                 {
                     chosen,
                     host.Find<TextBlock>("CompanionCharacterDescriptionText"),
                     Part<TextBlock>(host.Find<SettingsRow>("SensitivityRow"), "DescriptionText"),
                     Part<TextBlock>(host.Find<SettingsRow>("AnimationRow"), "DescriptionText"),
                 })
        {
            Assert.Equal((10d, 13d), (text.FontSize, text.LineHeight));
        }
    });

    [Fact]
    public void ActionIconsAreDecorativeVectorsInNamedButtons() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture, fullHeight: true);
        var specs = new[]
        {
            (Button: "OpenHistoryButton", Icon: "OpenHistoryChartIcon", Name: "open_usage_history", Figures: 2),
            (Button: "ClearHistoryButton", Icon: "ClearHistoryTrashIcon", Name: "clear_usage_history", Figures: 5),
            (Button: "OpenCodexUsageButton", Icon: "OpenCodexExternalLinkIcon", Name: "open_usage_page", Figures: 3),
        };

        foreach (var spec in specs)
        {
            var button = host.Find<Button>(spec.Button);
            Assert.Equal(L10n.T(spec.Name, AppLanguage.English), AutomationProperties.GetName(button));
            Assert.Equal(L10n.T(spec.Name, AppLanguage.English), button.ToolTip);

            var icon = Assert.IsType<System.Windows.Shapes.Path>(button.Content);
            Assert.Equal(spec.Icon, icon.Name);
            Assert.Equal((12d, 12d, Stretch.Uniform), (icon.Width, icon.Height, icon.Stretch));
            Assert.Same(button.Foreground, icon.Stroke);
            Assert.Equal((1.5, PenLineJoin.Round), (icon.StrokeThickness, icon.StrokeLineJoin));
            Assert.Equal((PenLineCap.Round, PenLineCap.Round), (icon.StrokeStartLineCap, icon.StrokeEndLineCap));
            Assert.False(icon.Focusable);
            Assert.False(icon.IsHitTestVisible);
            Assert.Empty(AutomationProperties.GetName(icon));

            var geometry = icon.Data.GetFlattenedPathGeometry();
            Assert.True(geometry.Figures.Count >= spec.Figures, $"{spec.Icon} lost its detail.");
            Assert.True(geometry.Bounds.Width >= 8 && geometry.Bounds.Height >= 8, $"{spec.Icon} is too small.");
        }
    });

    [Fact]
    public void PlanBadgesAreSmallerThanInTheDropdown() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture, fullHeight: true);

        var badges = WpfTestHost.Descendants<PlanBadge>(host.Window.AccountList).ToArray();

        Assert.Equal(["ClaudeAccountPlanBadge", "CodexAccountPlanBadge", "PlanBadge"], badges.Select(badge => badge.Name));
        Assert.All(badges, badge =>
        {
            var scale = Assert.IsType<ScaleTransform>(badge.RenderTransform);
            Assert.Equal((0.85, 0.85), (scale.ScaleX, scale.ScaleY));
        });
    });

    private static ListBoxItem[] Items(ListBox list) => [.. WpfTestHost.Descendants<ListBoxItem>(list)];

    private static T Part<T>(FrameworkElement control, string name)
        where T : FrameworkElement =>
        Assert.Single(WpfTestHost.Descendants<T>(control), part => part.Name == name);

    private static void AssertSwitch(SettingsSwitch control, Size track, Size thumb)
    {
        Assert.Equal(track, control.RenderSize);
        Assert.Equal(thumb, Part<SettingsPill>(control, "PART_Thumb").RenderSize);
    }

    private static bool IsTrimmed(TextBlock text)
    {
        var free = new TextBlock
        {
            Text = text.Text,
            FontFamily = text.FontFamily,
            FontSize = text.FontSize,
            FontWeight = text.FontWeight,
        };
        free.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return free.DesiredSize.Width > text.ActualWidth + 1;
    }
}
