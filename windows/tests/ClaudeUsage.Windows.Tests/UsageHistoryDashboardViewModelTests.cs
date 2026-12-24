using System.Globalization;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class UsageHistoryDashboardViewModelTests : IDisposable
{
    private readonly HistoryDashboardFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void ScopeBuildsOnlyRequestedSeriesAndCalculatesResetSummary()
    {
        _fixture.Record(30, new UsageHistorySnapshot(claudeFiveHour: 50, openAIFiveHour: 10));
        _fixture.Record(20, new UsageHistorySnapshot(claudeFiveHour: 20, openAIFiveHour: 30));

        using var viewModel = _fixture.CreateViewModel();
        viewModel.Scope = UsageHistoryProviderScope.Claude;

        Assert.NotEmpty(viewModel.Series);
        Assert.All(viewModel.Series, series => Assert.Equal(UsageProvider.Claude, series.Provider));
        Assert.Equal("50%", viewModel.PeakText);
        Assert.Equal("-30.0%p", viewModel.ChangeText);
        Assert.Equal("2", viewModel.SampleCountText);
        Assert.Equal("1", viewModel.ResetCountText);
        Assert.True(viewModel.HasDetectedResets);
        Assert.False(viewModel.IsChangeNonNegative);
        Assert.True(viewModel.HasChartData);
    }

    [Fact]
    public void HourRangeExcludesOlderSamples()
    {
        _fixture.Record(120, new UsageHistorySnapshot(openAIFiveHour: 8));
        _fixture.Record(20, new UsageHistorySnapshot(openAIFiveHour: 22));

        using var viewModel = _fixture.CreateViewModel();
        viewModel.Range = UsageHistoryRange.Hour;

        Assert.Equal("1", viewModel.SampleCountText);
        Assert.Equal("22%", viewModel.PeakText);
        Assert.All(viewModel.Series, series => Assert.Single(series.Points));
    }

    [Theory]
    [InlineData(UsageHistoryRange.Hour, 1)]
    [InlineData(UsageHistoryRange.Day, 2)]
    [InlineData(UsageHistoryRange.Week, 3)]
    [InlineData(UsageHistoryRange.TwoWeeks, 4)]
    public void EachRangeCountsBackFromNowIncludingItsBoundary(UsageHistoryRange range, int expected)
    {
        foreach (var days in new[] { 15, 14, 7, 1 })
        {
            _fixture.Record(days * 24 * 60, new UsageHistorySnapshot(claudeWeekly: days));
        }

        _fixture.Record(60, new UsageHistorySnapshot(claudeWeekly: 1));
        using var viewModel = _fixture.CreateViewModel();

        viewModel.Range = range;

        Assert.Equal(expected.ToString(CultureInfo.InvariantCulture), viewModel.SampleCountText);
    }

    [Fact]
    public void StoreChangesRefreshOpenDashboardState()
    {
        using var viewModel = _fixture.CreateViewModel();
        Assert.False(viewModel.HasSamples);
        Assert.False(viewModel.HasChartData);

        _fixture.Record(0, new UsageHistorySnapshot(claudeWeekly: 42));

        Assert.True(viewModel.HasSamples);
        Assert.True(viewModel.HasChartData);
        Assert.Equal("1", viewModel.SampleCountText);

        _fixture.Store.Clear();

        Assert.False(viewModel.HasSamples);
        Assert.False(viewModel.HasChartData);
        Assert.Equal("0", viewModel.SampleCountText);
    }

    [Fact]
    public void SeriesOrderAndPaletteMatchTheMacDashboard()
    {
        _fixture.Record(0, new UsageHistorySnapshot(
            claudeFiveHour: 48,
            claudeWeekly: 20,
            openAIFiveHour: 30,
            openAIWeekly: 17,
            geminiFiveHour: 5,
            geminiWeekly: 6,
            claudeModelCounters: [new UsageHistoryCounter("fable", "Claude Fable", 45)],
            openAIModelCounters: [new UsageHistoryCounter("spark", "Codex Spark", 12)]));

        using var viewModel = _fixture.CreateViewModel();

        Assert.Equal(
            [
                ("gemini-five-hour", "Gemini · 5-hour", "#FF0088FF"),
                ("gemini-weekly", "Gemini · 7-day", "#FF34C759"),
                ("claude-five-hour", "Claude · 5-hour", "#FFFF8D28"),
                ("claude-weekly", "Claude · weekly", "#FFCB30E0"),
                ("codex-five-hour", "Codex · 5-hour", "#FFFF383C"),
                ("codex-weekly", "Codex · weekly", "#FF00C0E8"),
                ("claude-fable", "Claude Fable", "#FFFFCC00"),
                ("codex-spark", "Codex Spark", "#FF6B68FF"),
            ],
            viewModel.Series.Select(series => (series.Id, series.Label, ColorOf(series))));
    }

    [Fact]
    public void ColorsFollowTheOrderInWhichLinesFirstAppear()
    {
        _fixture.Record(10, new UsageHistorySnapshot(openAIWeekly: 17));
        _fixture.Record(5, new UsageHistorySnapshot(openAIWeekly: 18, claudeFiveHour: 4, geminiWeekly: 1));

        using var viewModel = _fixture.CreateViewModel();

        Assert.Equal(
            ["codex-weekly", "gemini-weekly", "claude-five-hour"],
            viewModel.Series.Select(series => series.Id));
        Assert.Equal("#FF0088FF", ColorOf(viewModel.Series[0]));
    }

    [Fact]
    public void DarkWindowUsesTheDarkSystemColors()
    {
        _fixture.Settings.Appearance = AppearanceMode.Dark;
        _fixture.Record(0, new UsageHistorySnapshot(claudeFiveHour: 48));

        using var viewModel = _fixture.CreateViewModel();

        Assert.Equal("#FF0091FF", ColorOf(Assert.Single(viewModel.Series)));
    }

    [Fact]
    public void ModelMaximumIsDrawnOnlyWhenSingleModelsWereNotStored()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeModelMaximum: 26, openAIModelMaximum: 12));
        _fixture.Record(5, new UsageHistorySnapshot(
            claudeModelMaximum: 27,
            claudeModelCounters: [new UsageHistoryCounter("fable", "Claude Fable", 27)]));

        _fixture.Settings.Language = AppLanguage.Korean;
        using var viewModel = _fixture.CreateViewModel();

        Assert.Equal(
            [
                ("claude-model-maximum", "Claude · Model", 1),
                ("codex-model-maximum", "Codex · Model", 1),
                ("claude-fable", "Claude Fable", 1),
            ],
            viewModel.Series.Select(series => (series.Id, series.Label, series.Points.Count)));
    }

    [Fact]
    public void RenamedModelStaysOneLineWithItsLatestName()
    {
        _fixture.Record(10, new UsageHistorySnapshot(
            claudeModelCounters: [new UsageHistoryCounter("m", "Old name", 10)]));
        _fixture.Record(5, new UsageHistorySnapshot(
            claudeModelCounters: [new UsageHistoryCounter("m", "New name", 11)]));

        using var viewModel = _fixture.CreateViewModel();

        var series = Assert.Single(viewModel.Series);
        Assert.Equal("New name", series.Label);
        Assert.Equal([10d, 11d], series.Points.Select(point => point.Utilization));
    }

    [Fact]
    public void GeminiScopeShowsGeminiAlone()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeWeekly: 60, geminiFiveHour: 5, geminiWeekly: 6));
        _fixture.Record(5, new UsageHistorySnapshot(claudeWeekly: 70, geminiFiveHour: 9, geminiWeekly: 6));
        using var viewModel = _fixture.CreateViewModel();

        viewModel.Scope = UsageHistoryProviderScope.Gemini;

        Assert.Equal(["gemini-five-hour", "gemini-weekly"], viewModel.Series.Select(series => series.Id));
        Assert.Equal("9%", viewModel.PeakText);
        Assert.Equal("+3.0%p", viewModel.ChangeText);
        Assert.False(viewModel.CostIncludesClaude);
        Assert.False(viewModel.CostIncludesCodex);
    }

    [Theory]
    [InlineData(UsageHistoryProviderScope.All, true, true)]
    [InlineData(UsageHistoryProviderScope.Claude, true, false)]
    [InlineData(UsageHistoryProviderScope.Codex, false, true)]
    public void CostRowsFollowTheScope(UsageHistoryProviderScope scope, bool claude, bool codex)
    {
        using var viewModel = _fixture.CreateViewModel();

        viewModel.Scope = scope;

        Assert.Equal((claude, codex), (viewModel.CostIncludesClaude, viewModel.CostIncludesCodex));
    }

    [Fact]
    public void SingleVisibleServiceReplacesTheScopeUntilASecondOneReturns()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeWeekly: 60, openAIWeekly: 30, geminiWeekly: 6));
        using var viewModel = _fixture.CreateViewModel();
        viewModel.Scope = UsageHistoryProviderScope.Claude;
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _fixture.Settings.SetProviderVisible(UsageProvider.Claude, visible: false);
        _fixture.Settings.SetProviderVisible(UsageProvider.Gemini, visible: false);

        Assert.Equal(UsageHistoryProviderScope.Codex, viewModel.ActiveScope);
        Assert.False(viewModel.IsScopePickerVisible);
        Assert.Equal("codex-weekly", Assert.Single(viewModel.Series).Id);
        Assert.Equal("30%", viewModel.PeakText);
        Assert.Contains(nameof(viewModel.IsScopePickerVisible), changed);
        Assert.Contains(nameof(viewModel.CostIncludesClaude), changed);

        _fixture.Settings.SetProviderVisible(UsageProvider.Gemini, visible: true);

        Assert.True(viewModel.IsScopePickerVisible);
        Assert.Equal(UsageHistoryProviderScope.Claude, viewModel.ActiveScope);
        Assert.Equal("60%", viewModel.PeakText);
    }

    [Fact]
    public void HiddenServiceKeepsItsPastInTheDashboard()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeWeekly: 60, openAIWeekly: 30, geminiWeekly: 6));
        _fixture.Settings.SetProviderVisible(UsageProvider.Claude, visible: false);

        using var viewModel = _fixture.CreateViewModel();

        Assert.Equal(UsageHistoryProviderScope.All, viewModel.ActiveScope);
        Assert.Contains(viewModel.Series, series => series.Provider == UsageProvider.Claude);
        Assert.Equal("60%", viewModel.PeakText);
        Assert.Equal(
            ["All", "Claude", "Codex", "Gemini"],
            viewModel.ScopeOptions.Select(option => option.Label));
    }

    [Fact]
    public void ScopeWithoutPointsIsEmptyAlthoughSamplesAreCounted()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeWeekly: 60));
        using var viewModel = _fixture.CreateViewModel();

        viewModel.Scope = UsageHistoryProviderScope.Gemini;

        Assert.False(viewModel.HasChartData);
        Assert.True(viewModel.HasSamples);
        Assert.Equal("1", viewModel.SampleCountText);
        Assert.Equal(("—", "—", "0"), (viewModel.PeakText, viewModel.ChangeText, viewModel.ResetCountText));
        Assert.True(viewModel.IsChangeNonNegative);
    }

    [Theory]
    [InlineData(46.5, 46.5, "46%", "+0.0%p")]
    [InlineData(47.5, 12.3, "48%", "-35.2%p")]
    [InlineData(0, 100, "100%", "+100.0%p")]
    [InlineData(10, 10.04, "10%", "+0.0%p")]
    [InlineData(10.04, 10, "10%", "-0.0%p")]
    public void NumbersAreWrittenLikeOnMacInEveryRegion(double first, double last, string peak, string change)
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            _fixture.Record(10, new UsageHistorySnapshot(claudeWeekly: first));
            _fixture.Record(5, new UsageHistorySnapshot(claudeWeekly: last));
            using var viewModel = _fixture.CreateViewModel();

            Assert.Equal((peak, change), (viewModel.PeakText, viewModel.ChangeText));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void CountsAreNotGrouped()
    {
        var summary = new UsageHistorySummary(Peak: null, Change: null, SampleCount: 1234, ResetCount: 2);

        Assert.Equal(("1234", "2"), (summary.SampleCountText, summary.ResetCountText));
    }

    [Fact]
    public void ChangeNeedsTwoReadingsAndSkipsSamplesWithoutThem()
    {
        _fixture.Record(20, new UsageHistorySnapshot(claudeWeekly: 60));
        _fixture.Record(10, new UsageHistorySnapshot(openAIWeekly: 90));
        using var viewModel = _fixture.CreateViewModel();
        viewModel.Scope = UsageHistoryProviderScope.Claude;
        Assert.Equal("—", viewModel.ChangeText);

        _fixture.Record(0, new UsageHistorySnapshot(claudeWeekly: 40));

        Assert.Equal("-20.0%p", viewModel.ChangeText);
        Assert.Equal("0", viewModel.ResetCountText);
    }

    [Fact]
    public void LanguageChangeRenamesEverythingAndKeepsTheChoices()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeFiveHour: 60, geminiWeekly: 5));
        using var viewModel = _fixture.CreateViewModel();
        viewModel.Range = UsageHistoryRange.Week;
        viewModel.Scope = UsageHistoryProviderScope.Gemini;

        _fixture.Settings.Language = AppLanguage.Korean;

        Assert.Equal(["1시간", "24시간", "7일", "14일"], viewModel.RangeOptions.Select(option => option.Label));
        Assert.Equal(
            ["전체", "Claude", "Codex", "Gemini"],
            viewModel.ScopeOptions.Select(option => option.ToString()));
        Assert.Equal(
            (UsageHistoryRange.Week, UsageHistoryProviderScope.Gemini),
            (viewModel.Range, viewModel.Scope));
        Assert.Equal("Gemini · 7일", Assert.Single(viewModel.Series).Label);
    }

    [Fact]
    public void TurningHistoryOffShowsThePauseNoteAndKeepsTheChart()
    {
        _fixture.Record(10, new UsageHistorySnapshot(claudeFiveHour: 60));
        using var viewModel = _fixture.CreateViewModel();
        Assert.False(viewModel.IsTrackingDisabled);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _fixture.Settings.UsageHistoryEnabled = false;

        Assert.True(viewModel.IsTrackingDisabled);
        Assert.Contains(nameof(viewModel.IsTrackingDisabled), changed);
        Assert.True(viewModel.HasChartData);
    }

    [Fact]
    public void DisposedDashboardNoLongerFollowsChanges()
    {
        var viewModel = _fixture.CreateViewModel();
        viewModel.Dispose();
        viewModel.Dispose();

        _fixture.Record(0, new UsageHistorySnapshot(claudeWeekly: 42));

        Assert.False(viewModel.HasSamples);
    }

    private static string ColorOf(UsageHistoryChartSeries series) =>
        Assert.IsType<SolidColorBrush>(series.Brush).Color.ToString(CultureInfo.InvariantCulture);
}
