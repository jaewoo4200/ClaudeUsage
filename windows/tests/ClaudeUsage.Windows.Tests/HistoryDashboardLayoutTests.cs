using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Lays the real window content out without showing a window.</summary>
public sealed class HistoryDashboardLayoutTests
{
    [Fact]
    public void ChartBlockHasTheMacHeightsAndTheCostCardFollowsIt() => WithDashboard(
        (_, dashboard) =>
        {
            Assert.Equal(245, dashboard.Element("HistoryChartArea").ActualHeight);
            Assert.Equal(93, dashboard.Top("HistoryControlsGrid"));
            Assert.Equal(135, dashboard.Top("HistorySummary"));
            Assert.Equal(240, dashboard.Top("HistoryChartArea"), precision: 0);
            Assert.InRange(dashboard.Top("CostSectionHost"), 550, 558);
            Assert.Equal(
                dashboard.Top("CostSectionHost") + 100 + 18,
                dashboard.Top("HistoryCostNote"),
                precision: 3);
            Assert.Equal(Visibility.Collapsed, dashboard.Element("HistoryEmptyState").Visibility);
            Assert.Equal(716, dashboard.Element("HistorySummary").ActualWidth);
        },
        prepare: fixture => fixture.RecordScreenshotSamples());

    [Fact]
    public void CostCardStaysInEveryScope() => WithDashboard(
        (_, dashboard) =>
        {
            foreach (var scope in Enum.GetValues<UsageHistoryProviderScope>())
            {
                dashboard.ViewModel.Scope = scope;
                dashboard.Layout();

                Assert.True(dashboard.Window.CostSection.ActualHeight > 0);
                Assert.Equal(Visibility.Visible, dashboard.Element("HistoryCostNote").Visibility);
            }
        });

    [Fact]
    public void EmptyScopeReplacesChartAndTitle() => WithDashboard(
        (_, dashboard) =>
        {
            Assert.Equal(Visibility.Collapsed, dashboard.Element("HistoryChartSection").Visibility);
            Assert.Equal(Visibility.Visible, dashboard.Element("HistoryEmptyState").Visibility);
            Assert.Equal(245, dashboard.Element("HistoryEmptyState").ActualHeight);
            Assert.False(dashboard.Element("ClearHistoryButton").IsEnabled);
        });

    [Fact]
    public void ScopePickerLeavesWhileOneServiceIsShownAndKeepsItsChoice() => WithDashboard(
        (fixture, dashboard) =>
        {
            var picker = Assert.IsType<ListBox>(dashboard.Element("HistoryScopePicker"));
            picker.SelectedValue = UsageHistoryProviderScope.Codex;
            Assert.Equal(UsageHistoryProviderScope.Codex, dashboard.ViewModel.Scope);

            fixture.Settings.SetProviderVisible(UsageProvider.Codex, visible: false);
            fixture.Settings.SetProviderVisible(UsageProvider.Gemini, visible: false);
            dashboard.Layout();
            Assert.Equal(Visibility.Collapsed, picker.Visibility);

            fixture.Settings.SetProviderVisible(UsageProvider.Gemini, visible: true);
            dashboard.Layout();
            Assert.Equal(Visibility.Visible, picker.Visibility);
            Assert.Equal(UsageHistoryProviderScope.Codex, picker.SelectedValue);
        });

    [Fact]
    public void PickersKeepTheirSelectionWhenTheLanguageChanges() => WithDashboard(
        (fixture, dashboard) =>
        {
            var picker = Assert.IsType<ListBox>(dashboard.Element("HistoryRangePicker"));
            picker.SelectedValue = UsageHistoryRange.Week;

            fixture.Settings.Language = AppLanguage.Korean;
            dashboard.Layout();

            Assert.Equal(UsageHistoryRange.Week, picker.SelectedValue);
            Assert.Equal(UsageHistoryRange.Week, dashboard.ViewModel.Range);
            Assert.Equal("7일", Assert.IsType<UsageHistoryOption<UsageHistoryRange>>(picker.SelectedItem).Label);
        });

    [Fact]
    public void ClearButtonAsksTheCallerToClear()
    {
        var requests = 0;
        WithDashboard(
            (_, dashboard) =>
            {
                var button = Assert.IsType<Button>(dashboard.Element("ClearHistoryButton"));
                Assert.True(button.IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            },
            prepare: fixture => fixture.Record(1, new UsageHistorySnapshot(claudeWeekly: 5)),
            clearHistory: () => requests++);
        Assert.Equal(1, requests);
    }

    [Fact]
    public void PauseNoteIsShownOnlyWhileHistoryIsOff() => WithDashboard(
        (fixture, dashboard) =>
        {
            Assert.Equal(Visibility.Collapsed, dashboard.Element("HistoryTrackingOffNote").Visibility);

            fixture.Settings.UsageHistoryEnabled = false;
            dashboard.Layout();

            Assert.Equal(Visibility.Visible, dashboard.Element("HistoryTrackingOffNote").Visibility);
        });

    [Theory]
    [InlineData(760, 560, false)]
    [InlineData(760, 1000, false)]
    [InlineData(640, 480, false)]
    [InlineData(500, 400, true)]
    public void ContentNeverNeedsHorizontalScrollingAboveTheMinimumWidth(
        double width,
        double height,
        bool scrollsHorizontally) => WithDashboard(
        (_, dashboard) =>
        {
            var body = Assert.IsType<ScrollViewer>(dashboard.Element("HistoryBodyScroll"));

            Assert.Equal(width, body.ViewportWidth);
            Assert.Equal(scrollsHorizontally, body.ScrollableWidth > 0);
            Assert.Equal(height < 800, body.ScrollableHeight > 0);
        },
        prepare: RecordEveryLine,
        width: width,
        height: height);

    [Fact]
    public void LegendTakesItsSecondLineFromThePlot() => WithDashboard(
        (_, dashboard) =>
        {
            var chart = dashboard.Chart;
            var oneLine = chart.ActualHeight;

            RecordEveryLine(dashboard.Fixture);
            dashboard.Layout();

            Assert.Equal(245, dashboard.Element("HistoryChartArea").ActualHeight);
            Assert.Equal(oneLine - 15, chart.ActualHeight, precision: 0);
        },
        prepare: fixture => fixture.RecordScreenshotSamples());

    [Fact]
    public void TimeLabelsStayInsideThePlotAndShortenWhenTheyDoNotFit() => WithDashboard(
        (_, dashboard) =>
        {
            const double PercentLabels = 34;
            var chart = dashboard.Chart;
            var plotRight = chart.ActualWidth - PercentLabels;

            var timeLabels = GlyphBounds(VisualTreeHelper.GetDrawing(chart))
                .Where(bounds => bounds.Top >= chart.ActualHeight - 18)
                .ToArray();

            Assert.NotEmpty(timeLabels);
            Assert.All(timeLabels, bounds => Assert.True(bounds.Right <= plotRight + 0.5));
        },
        prepare: fixture =>
        {
            // The last tick, on the hour, is seven minutes before the end of a 14.8-hour span.
            for (var index = 0; index < 90; index++)
            {
                fixture.Record(890 - (index * 10), new UsageHistorySnapshot(claudeWeekly: index));
            }
        });

    [Theory]
    [InlineData(20, 40)]
    [InlineData(39, 78)]
    [InlineData(40, 0)]
    public void PointsAreDrawnOnlyWhileThereAreFewerThanEighty(int samples, int expectedPoints) => WithDashboard(
        (_, dashboard) => Assert.Equal(expectedPoints, EllipseCount(VisualTreeHelper.GetDrawing(dashboard.Chart))),
        prepare: fixture =>
        {
            for (var index = 0; index < samples; index++)
            {
                fixture.Record(index * 5, new UsageHistorySnapshot(claudeWeekly: index, openAIWeekly: 50));
            }
        });

    [Theory]
    [MemberData(nameof(Looks))]
    public void EveryAppearanceAndLanguageFitsTheMinimumWindow(ThemeKind theme, AppearanceMode look, AppLanguage language) =>
        WithDashboard(
            (_, dashboard) =>
            {
                foreach (var name in new[] { "HistoryRangePicker", "HistoryScopePicker" })
                {
                    var picker = Assert.IsType<ListBox>(dashboard.Element(name));
                    foreach (var option in picker.Items)
                    {
                        var item = Assert.IsType<ListBoxItem>(picker.ItemContainerGenerator.ContainerFromItem(option));
                        var label = Assert.Single(Descendants<TextBlock>(item));
                        Assert.NotEmpty(label.Text);
                        Assert.True(label.ActualWidth <= item.ActualWidth, $"{label.Text} does not fit");
                        Assert.InRange(
                            item.TranslatePoint(new System.Windows.Point(item.ActualWidth, 0), picker).X,
                            0,
                            picker.ActualWidth + 0.5);
                    }
                }

                Assert.True(dashboard.Chart.ActualHeight > 150);
            },
            prepare: fixture =>
            {
                fixture.Settings.Theme = theme;
                fixture.Settings.Appearance = look;
                fixture.Settings.Language = language;
                RecordEveryLine(fixture);
            },
            width: 640,
            height: 480);

    [Fact]
    public void SelectedSegmentUsesTheAccentForeground() => WithDashboard(
        (_, dashboard) =>
        {
            var picker = Assert.IsType<ListBox>(dashboard.Element("HistoryRangePicker"));
            var selected = Assert.IsType<ListBoxItem>(
                picker.ItemContainerGenerator.ContainerFromItem(picker.SelectedItem));

            var label = Assert.Single(Descendants<TextBlock>(selected));

            Assert.Same(dashboard.Window.FindResource("AccentForegroundBrush"), label.Foreground);
        });

    public static TheoryData<ThemeKind, AppearanceMode, AppLanguage> Looks()
    {
        var data = new TheoryData<ThemeKind, AppearanceMode, AppLanguage>();
        foreach (var theme in new[] { ThemeKind.Daangn, ThemeKind.Toss, ThemeKind.Hybrid })
        {
            foreach (var look in new[] { AppearanceMode.Light, AppearanceMode.Dark })
            {
                data.Add(theme, look, AppLanguage.Korean);
                data.Add(theme, look, AppLanguage.English);
            }
        }

        return data;
    }

    private static void RecordEveryLine(HistoryDashboardFixture fixture) => fixture.Record(
        2,
        new UsageHistorySnapshot(
            claudeFiveHour: 48,
            claudeWeekly: 20,
            openAIFiveHour: 30,
            openAIWeekly: 17,
            geminiFiveHour: 5,
            geminiWeekly: 6,
            claudeModelCounters: [new UsageHistoryCounter("fable", "Claude Fable", 45)],
            openAIModelCounters: [new UsageHistoryCounter("spark", "GPT-5-Codex-Spark", 12)]));

    private static IEnumerable<Rect> GlyphBounds(Drawing drawing) => drawing switch
    {
        GlyphRunDrawing glyphs => [glyphs.Bounds],
        DrawingGroup group => group.Children.SelectMany(GlyphBounds),
        _ => [],
    };

    private static int EllipseCount(Drawing drawing) => drawing switch
    {
        GeometryDrawing { Geometry: EllipseGeometry } => 1,
        DrawingGroup group => group.Children.Sum(EllipseCount),
        _ => 0,
    };

    private static IEnumerable<T> Descendants<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in Descendants<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static void WithDashboard(
        Action<HistoryDashboardFixture, Dashboard> check,
        Action<HistoryDashboardFixture>? prepare = null,
        Action? clearHistory = null,
        double width = 760,
        double height = 560) => WpfTestHost.Run(() =>
    {
        using var fixture = new HistoryDashboardFixture();
        prepare?.Invoke(fixture);
        using var dashboard = new Dashboard(fixture, clearHistory ?? (() => { }), width, height);
        check(fixture, dashboard);
    });

    private sealed class Dashboard : IDisposable
    {
        private readonly System.Windows.Size _size;
        private readonly FrameworkElement _surface;

        public Dashboard(HistoryDashboardFixture fixture, Action clearHistory, double width, double height)
        {
            Fixture = fixture;
            _size = new System.Windows.Size(width, height);
            ViewModel = fixture.CreateViewModel();
            Window = new UsageHistoryDashboardWindow(ViewModel, clearHistory);
            Window.CostSection.Content = new Border { Height = 100 };
            foreach (var name in new[] { "Colors", "Controls" })
            {
                Window.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"/ClaudeUsage.Windows;component/Resources/{name}.xaml", UriKind.Relative),
                });
            }

            ThemeResourceManager.ApplyResources(Window.Resources, fixture.Settings, highContrast: false);
            _surface = Element("HistorySurface");
            _surface.Width = width;
            _surface.Height = height;
            Layout();
        }

        public HistoryDashboardFixture Fixture { get; }

        public UsageHistoryDashboardViewModel ViewModel { get; }

        public UsageHistoryDashboardWindow Window { get; }

        public UsageHistoryChart Chart => Assert.Single(Descendants<UsageHistoryChart>(_surface));

        public FrameworkElement Element(string name) =>
            Assert.IsAssignableFrom<FrameworkElement>(Window.FindName(name));

        public double Top(string name) => Element(name).TranslatePoint(default, _surface).Y;

        public void Layout()
        {
            // Bindings and the viewport width settle between two passes.
            for (var pass = 0; pass < 2; pass++)
            {
                _surface.Measure(_size);
                _surface.Arrange(new Rect(_size));
                _surface.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            }
        }

        public void Dispose()
        {
            ViewModel.Dispose();
            Window.Close();
        }
    }
}
