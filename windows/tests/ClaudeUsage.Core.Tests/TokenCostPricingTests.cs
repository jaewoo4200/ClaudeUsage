using System.Text.Json;
using ClaudeUsage.Core.Cost;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class TokenCostPricingTests
{
    private const int Precision = 9;

    private static readonly DateTimeOffset Now = new(2026, 11, 24, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset PromotionEnd = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CodexCachedAndReasoningTokensAreNotCountedTwice()
    {
        var counts = Codex("""
            {"input_tokens":100000,"cached_input_tokens":80000,"cache_write_input_tokens":0,
             "output_tokens":10000,"reasoning_output_tokens":8000}
            """);

        Assert.Equal(new PricedTokenCounts(20_000, 10_000, 80_000), counts);
        Assert.Equal(0.148, TokenCostPricing.Cost("gpt-6.1-sol", counts, Now)!.Value, Precision);
    }

    [Theory]
    [InlineData("""{"input_tokens":10,"cached_input_tokens":11,"output_tokens":1}""")]
    [InlineData("""{"input_tokens":true,"output_tokens":1}""")]
    [InlineData("""{"input_tokens":10,"output_tokens":-1}""")]
    [InlineData("""{"input_tokens":10,"output_tokens":1,"cache_write_input_tokens":5}""")]
    [InlineData("""{"input_tokens":10,"output_tokens":1,"cache_write_input_tokens":11}""")]
    [InlineData("""{"input_tokens":10,"output_tokens":1,"reasoning_output_tokens":2}""")]
    [InlineData("""{"input_tokens":10,"output_tokens":1,"cached_input_tokens":null}""")]
    [InlineData("""{"input_tokens":10}""")]
    [InlineData("""{}""")]
    [InlineData("""[]""")]
    public void CodexUsageThatDoesNotAddUpHasNoCounts(string usage) => Assert.Null(Codex(usage));

    [Fact]
    public void ClaudeCacheWritesArePricedByLifetime()
    {
        var counts = Claude("""
            {"input_tokens":100,"output_tokens":200,"cache_read_input_tokens":1000,
             "cache_creation_input_tokens":300,
             "cache_creation":{"ephemeral_5m_input_tokens":100,"ephemeral_1h_input_tokens":200}}
            """);

        Assert.Equal(new PricedTokenCounts(100, 200, 1_000, 100, 200), counts);
        Assert.Equal(1_400, counts!.Prompt);
        Assert.Equal(0.0067, TokenCostPricing.Cost("claude-opus-5-5", counts, Now)!.Value, Precision);
    }

    [Theory]
    [InlineData("""{"input_tokens":100,"output_tokens":200,"cache_creation_input_tokens":300}""")]
    [InlineData("""{"input_tokens":100,"output_tokens":200,"cache_creation_input_tokens":300,"cache_creation":{"ephemeral_5m_input_tokens":100}}""")]
    [InlineData("""{"input_tokens":100,"output_tokens":200,"cache_creation_input_tokens":300,"cache_creation":{"ephemeral_5m_input_tokens":301}}""")]
    [InlineData("""{"input_tokens":100,"output_tokens":200,"cache_creation":{"ephemeral_5m_input_tokens":null}}""")]
    [InlineData("""{"input_tokens":1.5,"output_tokens":200}""")]
    [InlineData("""{"input_tokens":100}""")]
    public void ClaudeUsageWithUnknownPartsHasNoCounts(string usage) => Assert.Null(Claude(usage));

    [Theory]
    [InlineData("""{"input_tokens":100,"output_tokens":200,"cache_creation_input_tokens":0}""")]
    [InlineData("""{"input_tokens":100,"output_tokens":200}""")]
    [InlineData("""{"input_tokens":100,"output_tokens":"200","cache_creation":null}""")]
    public void ClaudeUsageWithoutCacheWritesNeedsNoLifetimes(string usage) =>
        Assert.Equal(new PricedTokenCounts(100, 200), Claude(usage));

    [Theory]
    [InlineData("gpt-6.2-astra", 8, 40, 0.4)]
    [InlineData("gpt-6.2-sol", 2, 10, 0.1)]
    [InlineData("gpt-6-astra", 10, 50, 1)]
    [InlineData("gpt-6.1-sol", 2, 10, 0.1)]
    [InlineData("gpt-5.6-sol", 4, 20, 0.4)]
    [InlineData("gpt-5.6", 4, 20, 0.4)]
    [InlineData("gpt-5.3-codex", 1.75, 14, 0.175)]
    [InlineData("claude-fable-5-2", 8, 40, 0.2)]
    [InlineData("claude-mythos-5-2", 8, 40, 0.2)]
    [InlineData("claude-opus-5-5", 4, 20, 0.2)]
    [InlineData("claude-sonnet-5-5", 2, 10, 0.1)]
    [InlineData("claude-fable-5-1", 10, 50, 0.25)]
    [InlineData("claude-mythos-5-1", 10, 50, 0.25)]
    [InlineData("claude-fable-5", 10, 50, 1)]
    [InlineData("claude-mythos-5", 10, 50, 1)]
    [InlineData("claude-opus-5", 5, 25, 0.5)]
    [InlineData("claude-opus-4-8", 5, 25, 0.5)]
    [InlineData("claude-opus-4-7", 5, 25, 0.5)]
    [InlineData("claude-opus-4-6", 5, 25, 0.5)]
    [InlineData("claude-sonnet-5", 2, 10, 0.2)]
    [InlineData("claude-sonnet-4-6", 3, 15, 0.3)]
    public void EveryListedModelUsesItsPublishedRates(string model, double input, double output, double read)
    {
        const int Tokens = 1_000;
        const double PerToken = 1.0 / 1_000_000;

        Assert.Equal(input * Tokens * PerToken, Cost(model, new(Tokens, 0)), Precision);
        Assert.Equal(output * Tokens * PerToken, Cost(model, new(0, Tokens)), Precision);
        Assert.Equal(read * Tokens * PerToken, Cost(model, new(0, 0, Tokens)), Precision);
    }

    [Theory]
    [InlineData("claude-opus-5-5", 2.0)]
    [InlineData("gpt-5.3-codex", 2.5)]
    public void LongCacheWritesCostMoreOutsideClaude(string model, double multiplier)
    {
        var input = Cost(model, new(1_000, 0));

        Assert.Equal(input * 1.25, Cost(model, new(0, 0, 0, CacheWriteShort: 1_000)), Precision);
        Assert.Equal(input * multiplier, Cost(model, new(0, 0, 0, 0, CacheWriteLong: 1_000)), Precision);
    }

    [Fact]
    public void LongPromptsRaiseTheWholeRequest()
    {
        Assert.Equal(1.215, Cost("gpt-6.1-sol", new(300_000, 1_000)), Precision);

        // The threshold itself still has the normal rate, and cache reads count towards it.
        Assert.Equal(0.554, Cost("gpt-6.1-sol", new(272_000, 1_000)), Precision);
        Assert.Equal(0.0732002, Cost("gpt-6.1-sol", new(1_000, 1_000, CacheRead: 271_001)), Precision);
        Assert.Equal(1.22, Cost("claude-opus-5-5", new(300_000, 1_000)), Precision);
    }

    [Theory]
    [InlineData("codex-auto-review")]
    [InlineData("gpt-6.1-sol-unknown")]
    [InlineData("GPT-6.1-SOL")]
    [InlineData("claude-opus-5-5-202611")]
    [InlineData("claude-opus-5-5-٢٠٢٦١١٠١")]
    [InlineData("")]
    [InlineData(null)]
    public void UnknownModelsAreNeverGuessed(string? model) =>
        Assert.Null(TokenCostPricing.Cost(model, new(300_000, 1_000), Now));

    [Theory]
    [InlineData("claude-opus-5-5-20261101")]
    [InlineData("claude-opus-5-5-2026-11-01")]
    public void AReleaseDateBehindTheModelDoesNotChangeItsPrice(string model) =>
        Assert.Equal(Cost("claude-opus-5-5", new(1_000, 1_000)), Cost(model, new(1_000, 1_000)));

    [Theory]
    [InlineData("gpt-5.6-sol")]
    [InlineData("gpt-5.6")]
    [InlineData("gpt-5.6-sol-20260901")]
    public void ThePromotionalPriceEndsOnTheFirstOfDecember(string model)
    {
        var counts = new PricedTokenCounts(300_000, 1_000);

        Assert.NotNull(TokenCostPricing.Cost(model, counts, PromotionEnd.AddSeconds(-1)));
        Assert.Null(TokenCostPricing.Cost(model, counts, PromotionEnd));
        Assert.Null(TokenCostPricing.Cost(model, counts, new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(9))));
    }

    [Fact]
    public void NegativeOrMissingCountsHaveNoCost()
    {
        Assert.Null(TokenCostPricing.Cost("claude-opus-5-5", null, Now));
        Assert.Null(TokenCostPricing.Cost("claude-opus-5-5", new(-1, 0), Now));
        Assert.Null(TokenCostPricing.Cost("claude-opus-5-5", new(0, 0, 0, 0, -1), Now));
        Assert.Equal(0, TokenCostPricing.Cost("claude-opus-5-5", new(0, 0), Now));
    }

    [Fact]
    public void AnUnknownCostIsNotZeroAndTheEstimateExpiresAtMidnight()
    {
        var unpriced = new TokenCostEstimate(Now).Include(null);
        Assert.Null(unpriced.AvailableUsd);
        Assert.Equal(1, unpriced.UnpricedRecords);

        var priced = unpriced.Include(0).Include(double.NaN).Include(double.PositiveInfinity).Include(-1);

        Assert.Equal(0, priced.AvailableUsd);
        Assert.Equal(1, priced.PricedRecords);
        Assert.Equal(4, priced.UnpricedRecords);
        Assert.Same(priced, priced.Current(Now.AddHours(1), TimeZoneInfo.Utc));
        Assert.Null(priced.Current(Now.AddDays(1), TimeZoneInfo.Utc));
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(0.0, "≈ $0.00")]
    [InlineData(0.001, "< $0.01")]
    [InlineData(0.01, "≈ $0.01")]
    [InlineData(12.34, "≈ $12.34")]
    [InlineData(1234.5, "≈ $1,234.50")]
    public void AmountsAreAlwaysWrittenAsAmericanDollars(double? value, string expected) =>
        Assert.Equal(expected, TokenCostEstimate.Display(value));

    private static double Cost(string model, PricedTokenCounts counts) =>
        TokenCostPricing.Cost(model, counts, Now)!.Value;

    private static PricedTokenCounts? Codex(string usage) => PricedTokenCounts.FromCodex(Parse(usage));

    private static PricedTokenCounts? Claude(string usage) => PricedTokenCounts.FromClaude(Parse(usage));

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
