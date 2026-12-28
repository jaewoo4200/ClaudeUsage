using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class CompanionTextTests
{
    [Theory]
    [InlineData(1_800_000_000, new[] { 0, 1, 2, 0, 1, 2 })]
    [InlineData(1_800_000_299, new[] { 0, 1, 2, 0, 1, 2 })]
    [InlineData(1_800_000_300, new[] { 1, 2, 0, 1, 2, 0 })]
    public void MessagesTakeTurnsEveryFiveMinutesWithAnOffsetPerMood(long unixSeconds, int[] expected)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);

        Assert.Equal(expected, Enum.GetValues<PetMood>().Select(mood => CompanionText.MessageIndex(mood, now)));
    }

    [Fact]
    public void MessageKeysNameTheMoodAndTheTurn()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

        Assert.Equal("pet_message_waiting", CompanionText.MessageKey(PetMood.Waiting, now));
        Assert.Equal("pet_message_calm_alt1", CompanionText.MessageKey(PetMood.Calm, now));
        Assert.Equal("pet_message_refreshed_alt2", CompanionText.MessageKey(PetMood.Refreshed, now));
        Assert.Equal("pet_mood_tired", CompanionText.TitleKey(PetMood.Tired));
    }

    [Theory]
    [InlineData(CompanionKind.Pico, "Pico is standing by quietly")]
    [InlineData(CompanionKind.Codex, "Codex Pet is standing by quietly")]
    [InlineData(CompanionKind.Mimo, "Mimo is standing by quietly")]
    public void CompanionsSpeakInTheirOwnName(CompanionKind companion, string expected) =>
        Assert.Equal(expected, CompanionText.InTheNameOf(companion, "Mimo is standing by quietly"));

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1_000, "1.0K")]
    [InlineData(2_500, "2.5K")]
    [InlineData(999_999, "1000.0K")]
    [InlineData(1_250_000, "1.2M")]
    [InlineData(1_350_000, "1.4M")]
    [InlineData(1_450_000, "1.4M")]
    [InlineData(2_000_000_000, "2.0B")]
    public void TokenCountsAreShortenedLikePrintf(long tokens, string expected) =>
        Assert.Equal(expected, CompanionText.CompactTokens(tokens));

    [Fact]
    public void DetailPrefersTokensThenRateThenPressure()
    {
        Assert.Equal(
            new CompanionDetail(CompanionDetailKind.Tokens, Tokens: "2.5K"),
            CompanionText.Detail(32, Trend(rate: 8, tokens: 2_500)));
        Assert.Equal(
            new CompanionDetail(CompanionDetailKind.Rate, 3.5),
            CompanionText.Detail(32, Trend(rate: 3.5, tokens: 0)));
        Assert.Equal(
            new CompanionDetail(CompanionDetailKind.Pressure, 32),
            CompanionText.Detail(32, Trend(rate: 0.1, tokens: null)));
        Assert.Equal(
            new CompanionDetail(CompanionDetailKind.NoHistory),
            CompanionText.Detail(null, UsageTrend.Empty));
    }

    [Theory]
    [InlineData(3.25, 3.2)]
    [InlineData(3.75, 3.8)]
    [InlineData(0.35, 0.3)]
    [InlineData(0.15, 0.1)]
    [InlineData(99.96, 100)]
    public void RatesRoundTheExactValueAndHalvesToEven(double rate, double expected) =>
        Assert.Equal(expected, CompanionText.Detail(50, Trend(rate, null)).Value);

    [Theory]
    [InlineData(32.5, 32)]
    [InlineData(33.5, 34)]
    [InlineData(0, 0)]
    public void PressureRoundsHalvesToEven(double pressure, double expected) =>
        Assert.Equal(expected, CompanionText.Detail(pressure, UsageTrend.Empty).Value);

    private static UsageTrend Trend(double? rate, long? tokens) => new([], null, rate, tokens, false);
}
