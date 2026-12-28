using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageMetricListTests
{
    private static readonly ClaudeUsageBreakdown Mix = new(null, null,
    [
        new ClaudeUsageBreakdownRow("claude_code", "Claude Code", 72),
        new ClaudeUsageBreakdownRow("chat", "Chats", 20),
        new ClaudeUsageBreakdownRow("cowork", "Cowork", 6),
        new ClaudeUsageBreakdownRow("other", "Other", 2),
    ]);

    [Theory]
    [InlineData(ThemeKind.Daangn, MetricDensity.Regular, 116)]
    [InlineData(ThemeKind.Toss, MetricDensity.Regular, 112)]
    [InlineData(ThemeKind.Hybrid, MetricDensity.Regular, 102)]
    [InlineData(ThemeKind.Donut, MetricDensity.Regular, 52)]
    [InlineData(ThemeKind.Halo, MetricDensity.Regular, 52)]
    [InlineData(ThemeKind.Aura, MetricDensity.Regular, 52)]
    [InlineData(ThemeKind.Daangn, MetricDensity.Compact, 48)]
    [InlineData(ThemeKind.Toss, MetricDensity.Compact, 56)]
    [InlineData(ThemeKind.Hybrid, MetricDensity.Compact, 57)]
    [InlineData(ThemeKind.Donut, MetricDensity.Compact, 44)]
    [InlineData(ThemeKind.Halo, MetricDensity.Compact, 44)]
    [InlineData(ThemeKind.Aura, MetricDensity.Compact, 44)]
    public void RowsHaveTheHeightsOfTheMacRows(ThemeKind theme, MetricDensity density, double expected) => Run(
        theme,
        density,
        fixture =>
        {
            foreach (var language in new[] { AppLanguage.Korean, AppLanguage.English })
            {
                fixture.Settings.Language = language;
                fixture.Host.Settle();

                Assert.InRange(fixture.Rows[0].ActualHeight, expected - 0.75, expected + 0.75);
            }
        });

    [Theory]
    [InlineData(MetricDensity.Regular)]
    [InlineData(MetricDensity.Compact)]
    public void ChangingBetweenGaugeThemesNeverChangesTheHeight(MetricDensity density)
    {
        var heights = new List<double>();
        foreach (var theme in new[] { ThemeKind.Donut, ThemeKind.Halo, ThemeKind.Aura })
        {
            Run(theme, density, fixture => heights.Add(fixture.List.ActualHeight), breakdown: Mix, sevenDay: 71);
        }

        Assert.InRange(heights[1], heights[0] - 0.5, heights[0] + 0.5);
        Assert.InRange(heights[2], heights[0] - 0.5, heights[0] + 0.5);
    }

    [Fact]
    public void RefreshKeepsRowElementsPinnedStateAndUpdatesValues() => Run(
        ThemeKind.Donut,
        MetricDensity.Regular,
        fixture =>
        {
            var elements = fixture.Rows.ToArray();
            fixture.Weekly.Row.IsPinned = true;

            fixture.Load(fiveHour: 64, sevenDay: 19, Mix);

            Assert.Equal(elements, fixture.Rows);
            Assert.True(fixture.Weekly.Row.IsOpen);
            Assert.Equal("64", fixture.Rows[0].Row.PercentText);
            Assert.Equal(64, Assert.Single(WpfTestHost.Descendants<DonutGauge>(fixture.Rows[0])).Reading.Utilization);
        },
        breakdown: Mix);

    [Fact]
    public void LimitThatDisappearsAndReturnsTakesItsPlaceAgain() => Run(
        ThemeKind.Halo,
        MetricDensity.Compact,
        fixture =>
        {
            var weekly = fixture.Weekly;

            fixture.Load(fiveHour: null, sevenDay: 18, null);
            Assert.Equal(["seven_day", "seven_day_fable"], fixture.Rows.Select(row => row.Row.Id));

            fixture.Load(fiveHour: 5, sevenDay: 18, null);
            Assert.Equal(["five_hour", "seven_day", "seven_day_fable"], fixture.Rows.Select(row => row.Row.Id));
            Assert.Same(weekly, fixture.Weekly);
        });

    [Fact]
    public void CountdownRunsOnlyWhileTheWindowCanBeSeen()
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new Fixture(ThemeKind.Daangn, MetricDensity.Regular, null, 18);
            Assert.False(fixture.List.IsCountingDown);

            fixture.Host.Show();
            Assert.True(fixture.List.IsCountingDown);
            Assert.NotNull(fixture.Clock.NextTick);

            fixture.Host.Hide();
            Assert.False(fixture.List.IsCountingDown);
            Assert.Null(fixture.Clock.NextTick);

            fixture.Host.Show();
            Assert.True(fixture.List.IsCountingDown);

            fixture.List.Visibility = Visibility.Collapsed;
            fixture.Host.Settle();
            Assert.False(fixture.List.IsCountingDown);
        });
    }

    [Fact]
    public void MinimizedWindowStopsTheCountdown() => Run(ThemeKind.Aura, MetricDensity.Compact, fixture =>
    {
        fixture.Host.Window.WindowState = WindowState.Minimized;
        fixture.Host.Settle();
        Assert.False(fixture.List.IsCountingDown);

        fixture.Host.Window.WindowState = WindowState.Normal;
        fixture.Host.Settle();
        Assert.True(fixture.List.IsCountingDown);
    });

    [Fact]
    public void ReopenedWindowShowsTheCurrentTimeAtOnce() => Run(ThemeKind.Donut, MetricDensity.Regular, fixture =>
    {
        Assert.Equal("1:00:00", fixture.Rows[0].Row.TimerText);
        fixture.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("0:59:59", fixture.Rows[0].Row.TimerText);

        fixture.Host.Hide();
        fixture.Time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal("0:59:59", fixture.Rows[0].Row.TimerText);
        fixture.Host.Show();

        Assert.Equal("0:49:59", fixture.Rows[0].Row.TimerText);
    });

    [Theory]
    [InlineData(ThemeKind.Halo, "3d 0h")]
    [InlineData(ThemeKind.Aura, "3d 0h")]
    [InlineData(ThemeKind.Donut, "3d 0h 0m")]
    [InlineData(ThemeKind.Toss, "3d 0h 0m")]
    public void OnlyTheBarThemesShortenTheWeeklyTime(ThemeKind theme, string expected) => Run(
        theme,
        MetricDensity.Regular,
        fixture => Assert.Equal(expected, fixture.Weekly.Row.TimerText));

    [Theory]
    [InlineData(ThemeKind.Daangn, true)]
    [InlineData(ThemeKind.Donut, true)]
    [InlineData(ThemeKind.Toss, false)]
    [InlineData(ThemeKind.Hybrid, false)]
    [InlineData(ThemeKind.Halo, false)]
    [InlineData(ThemeKind.Aura, false)]
    public void HoveringTheWeeklyRowShowsTheMixUntilThePointerLeaves(ThemeKind theme, bool hasCaption) => Run(
        theme,
        MetricDensity.Regular,
        fixture =>
        {
            Assert.Null(fixture.Legend);

            fixture.Enter(fixture.Weekly);
            var texts = WpfTestHost.Descendants<TextBlock>(fixture.Legend!).Select(text => text.Text).ToArray();
            Assert.Equal(hasCaption, texts.Contains("Mix of 18% weekly usage"));
            Assert.Contains("Code", texts);
            Assert.Contains("72%", texts);

            fixture.Weekly.EndHoverIfPointerLeft();
            fixture.Host.Settle();
            Assert.Null(fixture.Legend);
        },
        breakdown: Mix);

    [Fact]
    public void PinnedMixStaysOpenAfterThePointerLeaves() => Run(
        ThemeKind.Halo,
        MetricDensity.Regular,
        fixture =>
        {
            fixture.Enter(fixture.Weekly);
            fixture.Toggle();
            fixture.Weekly.EndHoverIfPointerLeft();
            fixture.Host.Settle();

            Assert.NotNull(fixture.Legend);
            Assert.True(Assert.Single(WpfTestHost.Descendants<ToggleButton>(fixture.Weekly)).IsChecked);

            fixture.Toggle();
            Assert.Null(fixture.Legend);
        },
        breakdown: Mix);

    [Fact]
    public void OpenMixColoursTheGaugeByService() => Run(
        ThemeKind.Halo,
        MetricDensity.Regular,
        fixture =>
        {
            var gauge = Assert.Single(WpfTestHost.Descendants<HaloBar>(fixture.Weekly));
            Assert.False(gauge.Reading.HasSegments);

            fixture.Enter(fixture.Weekly);

            Assert.Equal(["claude_code", "chat", "cowork", "other"], gauge.Reading.Segments!.Select(part => part.Key));
            Assert.Equal(18, gauge.Reading.Utilization);
        },
        breakdown: Mix);

    [Theory]
    [InlineData(ThemeKind.Daangn)]
    [InlineData(ThemeKind.Toss)]
    [InlineData(ThemeKind.Hybrid)]
    [InlineData(ThemeKind.Donut)]
    [InlineData(ThemeKind.Halo)]
    [InlineData(ThemeKind.Aura)]
    public void WidgetRowReportsGesturesAndLeavesTheMixToItsOwner(ThemeKind theme) => Run(
        theme,
        MetricDensity.Compact,
        fixture =>
        {
            var (hovers, presses) = (0, 0);
            fixture.List.BreakdownHovered += (_, _) => hovers++;
            fixture.List.BreakdownToggleRequested += (_, _) => presses++;

            fixture.Enter(fixture.Rows[0]);
            Assert.Equal(0, hovers);
            fixture.Enter(fixture.Weekly);
            Assert.Equal(204, fixture.Weekly.ActualWidth);
            Invoke(Assert.Single(WpfTestHost.Descendants<System.Windows.Controls.Button>(fixture.Weekly)));
            fixture.Host.Settle();

            Assert.Equal((1, 1), (hovers, presses));
            Assert.Null(fixture.Legend);
        },
        breakdown: Mix);

    [Fact]
    public void WidgetPanelStateColoursTheWeeklyGaugeAlsoAfterAThemeChange() => Run(
        ThemeKind.Donut,
        MetricDensity.Compact,
        fixture =>
        {
            fixture.List.IsBreakdownOpen = true;
            Assert.True(Assert.Single(WpfTestHost.Descendants<DonutGauge>(fixture.Weekly)).Reading.HasSegments);

            fixture.ChangeTheme(ThemeKind.Aura);

            Assert.True(Assert.Single(WpfTestHost.Descendants<AuraGauge>(fixture.Weekly)).Reading.HasSegments);
            Assert.False(Assert.Single(WpfTestHost.Descendants<AuraGauge>(fixture.Rows[0])).Reading.HasSegments);
        },
        breakdown: Mix);

    [Fact]
    public void ThemeChangeReplacesTheGaugesAndClosesAPinnedMix() => Run(
        ThemeKind.Daangn,
        MetricDensity.Regular,
        fixture =>
        {
            Assert.Equal(3, WpfTestHost.Descendants<UsageRing>(fixture.List).Count());
            fixture.Weekly.Row.IsPinned = true;

            fixture.ChangeTheme(ThemeKind.Hybrid);

            Assert.Empty(WpfTestHost.Descendants<UsageRing>(fixture.List));
            Assert.Equal(3, WpfTestHost.Descendants<UsageBar>(fixture.List).Count());
            Assert.Null(fixture.Legend);
        },
        breakdown: Mix);

    [Fact]
    public void LanguageChangeTranslatesTheRowsInPlace() => Run(ThemeKind.Daangn, MetricDensity.Regular, fixture =>
    {
        Assert.Equal("5-hour", fixture.Rows[0].Row.Title);

        fixture.Settings.Language = AppLanguage.Korean;
        fixture.Host.Settle();

        Assert.Equal("5시간", fixture.Rows[0].Row.Title);
        Assert.Contains(
            WpfTestHost.Descendants<TextBlock>(fixture.Rows[0]),
            text => text.Text == "적당히 쓰는 중이에요");
    });

    [Fact]
    public void AssistiveTechnologyReadsTheWholeRow() => Run(ThemeKind.Aura, MetricDensity.Regular, fixture =>
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(fixture.Weekly);

        Assert.Equal("7-day, 18%, 3d 0h", peer.GetName());
        Assert.Equal("metric-seven_day", peer.GetAutomationId());
        Assert.Equal(AutomationControlType.Group, peer.GetAutomationControlType());
    });

    [Fact]
    public void DisposedListIgnoresFurtherReadings() => Run(ThemeKind.Donut, MetricDensity.Regular, fixture =>
    {
        fixture.List.Dispose();
        fixture.Load(fiveHour: 90, sevenDay: 90, null);

        Assert.Empty(fixture.Rows);
        Assert.Null(fixture.Clock.NextTick);
    });

    private static void Run(
        ThemeKind theme,
        MetricDensity density,
        Action<Fixture> body,
        ClaudeUsageBreakdown? breakdown = null,
        double sevenDay = 18) => WpfTestHost.Run(() =>
        {
            using var fixture = new Fixture(theme, density, breakdown, sevenDay);
            fixture.Host.Show();
            body(fixture);
        });

    private static void Invoke(System.Windows.Controls.Button button) =>
        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();

    private sealed class Fixture : IDisposable
    {
        public Fixture(ThemeKind theme, MetricDensity density, ClaudeUsageBreakdown? breakdown, double sevenDay)
        {
            Settings = new AppSettings
            {
                Theme = theme,
                Appearance = AppearanceMode.Light,
                Language = AppLanguage.English,
            };
            Clock = new CountdownClock(Time);
            Store = new UsageStore(Settings, Time);
            Load(38, sevenDay, breakdown);
            List = new UsageMetricList(Store, UsageProvider.Claude, density, Clock);
            List.Width = List.LayoutWidth;
            Host = new WpfTestHost(Settings, List);
        }

        public ManualTimeProvider Time { get; } = new(UsageSamples.Now);

        public AppSettings Settings { get; }

        public UsageStore Store { get; }

        public CountdownClock Clock { get; }

        public UsageMetricList List { get; }

        public WpfTestHost Host { get; }

        public UsageMetricRow[] Rows => [.. List.Rows()];

        public UsageMetricRow Weekly => Rows.Single(row => row.Row.Id == "seven_day");

        public BreakdownLegend? Legend => WpfTestHost.Descendants<BreakdownLegend>(List).SingleOrDefault();

        public void Load(double? fiveHour, double? sevenDay, ClaudeUsageBreakdown? breakdown)
        {
            Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(
                UsageSamples.Claude(fiveHour, sevenDay, breakdown));
            Host?.Settle();
        }

        public void Enter(UIElement element)
        {
            element.RaiseEvent(new System.Windows.Input.MouseEventArgs(Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = Mouse.MouseEnterEvent,
            });
            Host.Settle();
        }

        public void Toggle()
        {
            var toggle = Assert.Single(WpfTestHost.Descendants<ToggleButton>(Weekly));
            ((IToggleProvider)new ToggleButtonAutomationPeer(toggle).GetPattern(PatternInterface.Toggle)).Toggle();
            Host.Settle();
        }

        public void ChangeTheme(ThemeKind theme)
        {
            Settings.Theme = theme;
            Host.ApplyTheme(Settings);
        }

        public void Dispose()
        {
            List.Dispose();
            Host.Dispose();
            Clock.Dispose();
            Store.Dispose();
        }
    }
}
