using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>From a claude.ai answer to what the surfaces show, for accounts without a session limit.</summary>
public sealed class ClaudeUltraUsageTests : IDisposable
{
    private const string Weekly =
        """
        "seven_day": {"utilization": 88, "resets_at": "2026-11-04T00:00:00.000Z"},
        "seven_day_fable": {"utilization": 64}
        """;

    private readonly AppSettings _settings = new() { Language = AppLanguage.English };
    private readonly UsageStore _store;

    public ClaudeUltraUsageTests() =>
        _store = new UsageStore(_settings, new ManualTimeProvider(UsageSamples.Now));

    public void Dispose() => _store.Dispose();

    [Theory]
    [InlineData("")]
    [InlineData("\"five_hour\": null,")]
    [InlineData("\"five_hour\": {},")]
    [InlineData("\"five_hour\": {\"utilization\": \"unknown\"},")]
    public void AMissingSessionWindowLeavesNoPlaceholder(string session)
    {
        Load($$"""{{{session}} {{Weekly}}}""");

        var rows = _store.MetricsFor(UsageProvider.Claude);
        Assert.Equal("Ultra", _store.PlanDisplayName(UsageProvider.Claude));
        Assert.Equal(["seven_day", "seven_day_fable"], rows.Select(row => row.Id));
        Assert.Equal([88, 64], rows.Select(row => row.Utilization));
        Assert.All(rows, row => Assert.True(row.IsWeekly));
        Assert.Equal(new DateTimeOffset(2026, 11, 4, 0, 0, 0, TimeSpan.Zero), rows[1].ResetsAt);
        Assert.Equal(rows[0].ResetsAt, rows[1].ResetsAt);
        Assert.Equal("88%", _store.MenuValue(UsageProvider.Claude));
    }

    [Theory]
    [InlineData("ultra")]
    [InlineData("max_20x")]
    [InlineData("pro")]
    [InlineData("max_5x")]
    public void ASessionLimitIsKeptAtZeroWithoutAReset(string tier)
    {
        Load($$"""{"five_hour": {"utilization": 0, "resets_at": null}, {{Weekly}}}""", tier);

        var rows = _store.MetricsFor(UsageProvider.Claude);
        Assert.Equal(["five_hour", "seven_day", "seven_day_fable"], rows.Select(row => row.Id));
        Assert.False(rows[0].IsWeekly);
        Assert.Equal(0, _store.PrimaryUtilization(UsageProvider.Claude));
        Assert.Equal("0%", _store.MenuValue(UsageProvider.Claude));
    }

    [Fact]
    public void ASessionLimitCanDisappearAndReturn()
    {
        Load($$"""{"five_hour": {"utilization": 37}, {{Weekly}}}""");
        Assert.Equal("37%", _store.MenuValue(UsageProvider.Claude));

        Load($$"""{ {{Weekly}} }""");
        Assert.Equal("88%", _store.MenuValue(UsageProvider.Claude));
        Assert.Equal(2, _store.MetricsFor(UsageProvider.Claude).Count);

        Load($$"""{"five_hour": {"utilization": 12}, {{Weekly}}}""");
        Assert.Equal("12%", _store.MenuValue(UsageProvider.Claude));
        Assert.Equal(3, _store.MetricsFor(UsageProvider.Claude).Count);
    }

    [Fact]
    public void AnAccountWithoutLimitsShowsNoReadingInsteadOfZero()
    {
        Load("{}");

        Assert.True(_store.Claude.IsLoaded);
        Assert.Empty(_store.MetricsFor(UsageProvider.Claude));
        Assert.Null(_store.PrimaryUtilization(UsageProvider.Claude));
        Assert.Equal("—", _store.MenuValue(UsageProvider.Claude));
    }

    [Fact]
    public void NoWeeklyLimitIsInventedForASessionOnlyAnswer()
    {
        Load("""{"five_hour": {"utilization": 25}}""");

        Assert.Equal(["five_hour"], _store.MetricsFor(UsageProvider.Claude).Select(row => row.Id));
        Assert.Equal("25%", _store.MenuValue(UsageProvider.Claude));
    }

    [Fact]
    public void HistoryRecordsTheWeeklyWindowAndNoSession()
    {
        Assert.True(_settings.SetProviderVisible(UsageProvider.Codex, false));
        Load($$"""{ {{Weekly}} }""");

        var snapshot = _store.HistorySnapshot();

        Assert.Equal(88, _store.HighestPrimaryUtilization);
        Assert.Null(snapshot.ClaudeFiveHour);
        Assert.Equal(88, snapshot.ClaudeWeekly);
        Assert.Equal(64, snapshot.ClaudeModelMaximum);
        Assert.Equal(88, snapshot.Pressure);
    }

    [Fact]
    public void TheBreakdownAndTheSonnetAndOpusLimitsAreNotRecorded()
    {
        Load(
            """
            {
              "seven_day": {"utilization": 35},
              "seven_day_sonnet": {"utilization": 97},
              "seven_day_opus": {"utilization": 98},
              "limits": [{"scope": {"model": {"display_name": "Fable"}}, "utilization": 26}],
              "seven_day_breakdown": {"rows": [{"key": "claude_code", "percent": 90}]}
            }
            """);

        Assert.Equal(
            ["seven_day", "seven_day_fable"],
            _store.MetricsFor(UsageProvider.Claude).Select(row => row.Id));
        Assert.Equal(90, _store.ClaudeWeeklyBreakdown?.Rows[0].Percent);
        Assert.Equal(
            ["seven_day_fable"],
            _store.HistorySnapshot().ClaudeModelCounters.Select(counter => counter.Id));
    }

    private void Load(string usage, string tier = "max_20x") =>
        _store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(new ClaudeAccountSnapshot(
            new ClaudeOrganization("fixture", null, ["claude_max"], tier),
            ClaudeUsageParser.Parse(usage)));
}
