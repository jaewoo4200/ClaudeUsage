using ClaudeUsage.Core.Cost;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class TodayTokensViewModelTests
{
    private static readonly DateTimeOffset Now = UsageSamples.Now;

    private readonly AppSettings _settings = new() { Language = AppLanguage.English, UsageHistoryEnabled = true };
    private readonly ManualTimeProvider _time = new(Now);
    private readonly UsageStore _store;

    public TodayTokensViewModelTests() => _store = new UsageStore(_settings, _time);

    [Theory]
    [InlineData(0L, 0L, "0", "0")]
    [InlineData(12_400L, 2_875_919L, "2.9M", "2.9M")]
    [InlineData(0L, null, "집계 대기", "Pending")]
    [InlineData(123L, null, "일부 123", "Partial 123")]
    public void TheShortTotalNamesWhatIsMissing(long claude, long? codex, string korean, string english)
    {
        var summary = new TodayTokenSummary(
            TodayTokenState.Available(claude),
            codex is { } tokens ? TodayTokenState.Available(tokens) : TodayTokenState.Pending,
            LatestCodexBucket: null);

        Assert.Equal(korean, TodayTokenText.DisplayTotal(summary, AppLanguage.Korean));
        Assert.Equal(english, TodayTokenText.DisplayTotal(summary, AppLanguage.English));
    }

    [Fact]
    public void TheShortTotalTellsAZeroFromAnUnknown()
    {
        var disabled = new TodayTokenSummary(TodayTokenState.Disabled, TodayTokenState.Available(2_875_919), null);
        var nothing = new TodayTokenSummary(TodayTokenState.Disabled, TodayTokenState.Unavailable, null);
        var partialZero = new TodayTokenSummary(TodayTokenState.Available(0), TodayTokenState.Unavailable, null);

        Assert.Equal("일부 2.9M", TodayTokenText.DisplayTotal(disabled, AppLanguage.Korean));
        Assert.Equal("조회 불가", TodayTokenText.DisplayTotal(nothing, AppLanguage.Korean));
        Assert.Equal("Partial 0", TodayTokenText.DisplayTotal(partialZero, AppLanguage.English));
    }

    [Fact]
    public void AFullTotalIsGroupedAndEveryProviderHasItsSource()
    {
        LoadBoth();

        var model = TodayTokensViewModel.From(_store);

        Assert.Equal(2_888_319.ToString("N0"), model.Total);
        Assert.Equal(["Claude", "Codex"], model.Providers.Select(row => row.Name));
        Assert.Equal([12_400.ToString("N0"), 2_875_919.ToString("N0")], model.Providers.Select(row => row.Value));
        Assert.Equal(
            $"Claude, {12_400:N0}, Claude Code on this PC · includes cache",
            model.Providers[0].AccessibleName);
        Assert.False(model.IsCodexPending);
        Assert.Null(model.LatestCodexReport);
    }

    [Fact]
    public void AMissingCodexDayShowsTheLatestReportWithoutUsingIt()
    {
        _store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex(todayTokens: null));
        _store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(0, Now);

        var model = TodayTokensViewModel.From(_store);

        Assert.Equal("Pending", model.Total);
        Assert.Equal(["0", "Pending"], model.Providers.Select(row => row.Value));
        Assert.True(model.IsCodexPending);
        Assert.Equal(
            new LatestCodexReport("Latest Codex server total · 2026-11-23", "900 tokens"),
            model.LatestCodexReport);
        Assert.Null(_store.HistorySnapshot().OpenAITodayTokens);
    }

    [Fact]
    public void YesterdaysClaudeCountIsPendingAndItsCostIsGone()
    {
        LoadBoth();
        _time.Advance(TimeSpan.FromDays(1));

        Assert.Equal("Pending", TodayTokensViewModel.From(_store).Providers[0].Value);
        var cost = TodayTokenCostViewModel.From(_store);
        Assert.Equal("—", cost.Total);
        Assert.All(cost.Rows, row => Assert.Equal(("—", null), (row.Amount, row.PartialNote)));
    }

    [Fact]
    public void HistoryOffStopsLocalCountingButKeepsTheServerCount()
    {
        LoadBoth();
        _settings.UsageHistoryEnabled = false;

        var model = TodayTokensViewModel.From(_store);
        var cost = TodayTokenCostViewModel.From(_store);

        Assert.Equal("Partial 2.9M", model.Total);
        Assert.Equal(["Local counting off", 2_875_919.ToString("N0")], model.Providers.Select(row => row.Value));
        Assert.Equal("—", cost.Total);
        Assert.Equal([new("Codex", "—", null), new TodayTokenCostRow("Claude Code", "—", null)], cost.Rows);
        Assert.Equal("Enable local usage history to estimate costs.", cost.Coverage);
    }

    [Fact]
    public void AnUnavailableCodexSaysSo()
    {
        _store.Codex = ProviderState<OpenAIUsageData>.NeedsLogin;

        var model = TodayTokensViewModel.From(_store);

        Assert.Equal("Unavailable", model.Providers[1].Value);
        Assert.False(model.IsCodexPending);
        Assert.Null(model.LatestCodexReport);
    }

    [Fact]
    public void HiddenProvidersAreLeftOutEverywhere()
    {
        LoadBoth();
        _settings.GeminiVisible = true;
        _settings.CodexVisible = false;

        var model = TodayTokensViewModel.From(_store);
        var cost = TodayTokenCostViewModel.From(_store);

        Assert.Equal(12_400.ToString("N0"), model.Total);
        Assert.Equal(["Claude", "Gemini"], model.Providers.Select(row => row.Name));
        Assert.Equal("Unavailable", model.Providers[1].Value);
        Assert.Contains("Google does not report", model.Providers[1].Source);
        Assert.Equal("Claude Code", Assert.Single(cost.Rows).Name);
        Assert.Equal("≈ $12.34", cost.Total);
    }

    [Fact]
    public void CostsAreSummedWithCodexFirstAndTheirGapsNamed()
    {
        LoadBoth();

        var cost = TodayTokenCostViewModel.From(_store);

        Assert.Equal("≈ $35.79", cost.Total);
        Assert.Equal(
            [
                new("Codex", "≈ $23.45", "20 priced · 3 unpriced · partial records"),
                new TodayTokenCostRow("Claude Code", "≈ $12.34", "10 priced · 2 unpriced · partial records"),
            ],
            cost.Rows);
        Assert.Equal($"Prices checked: {TokenCostPricing.CheckedAt} · USD", cost.PriceDate);
        _settings.Language = AppLanguage.Korean;
        Assert.Equal(
            "20건 반영 · 3건 단가/사용량 미확인 · 일부 기록",
            TodayTokenCostViewModel.From(_store).Rows[0].PartialNote);
    }

    [Fact]
    public void ACompleteEstimateHasNoNoteAndAnUnpricedOneNoAmount()
    {
        _store.CodexLocalCost = new TokenCostEstimate(Now, 0.004, PricedRecords: 1);
        _store.ClaudeLocalTokens = new ClaudeLocalTokenUsage(5, Now, new TokenCostEstimate(Now, UnpricedRecords: 4));

        var cost = TodayTokenCostViewModel.From(_store);

        Assert.Equal("< $0.01", cost.Total);
        Assert.Equal(new TodayTokenCostRow("Codex", "< $0.01", null), cost.Rows[0]);
        Assert.Equal(
            new TodayTokenCostRow("Claude Code", "—", "0 priced · 4 unpriced · partial records"),
            cost.Rows[1]);
        Assert.Equal("Codex, < $0.01", cost.Rows[0].AccessibleName);

        _store.CodexLocalCost = new TokenCostEstimate(Now, IncompleteScan: true);
        Assert.Equal(
            "0 priced · 0 unpriced · partial records",
            TodayTokenCostViewModel.From(_store).Rows[0].PartialNote);
    }

    [Theory]
    [InlineData(true, false, "≈ $12.34", "Claude Code")]
    [InlineData(false, true, "≈ $23.45", "Codex")]
    [InlineData(false, false, "—", null)]
    public void ASurfaceCanLimitTheCostToOneProvider(
        bool includesClaude,
        bool includesCodex,
        string total,
        string? onlyRow)
    {
        LoadBoth();

        var cost = TodayTokenCostViewModel.From(_store, includesClaude, includesCodex);

        Assert.Equal(total, cost.Total);
        Assert.Equal(onlyRow, cost.Rows.SingleOrDefault()?.Name);
    }

    [Fact]
    public void EveryTextOfTheTokenSurfacesExistsInBothLanguages()
    {
        string[] keys =
        [
            "widget_today_tokens", "today_tokens_details", "today_tokens_pending", "today_tokens_partial",
            "today_tokens_disabled", "today_tokens_unavailable", "provider_hidden", "today_tokens_claude_source",
            "today_tokens_codex_source", "today_tokens_codex_pending", "today_tokens_last_report",
            "today_tokens_unit", "gemini_tokens_not_reported", "today_cost_title", "today_cost_coverage",
            "today_cost_disabled", "today_cost_explanation", "today_cost_partial", "today_cost_price_date",
        ];

        Assert.All(keys, key =>
        {
            Assert.True(L10n.Contains(key), key);
            Assert.NotEqual(L10n.T(key, AppLanguage.Korean), L10n.T(key, AppLanguage.English));
        });
    }

    private void LoadBoth() => TokenControlHost.LoadBoth(_store);
}
