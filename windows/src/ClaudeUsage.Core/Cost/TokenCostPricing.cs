using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace ClaudeUsage.Core.Cost;

/// <summary>
/// Standard API rates bundled with the app. They say nothing about a subscription bill, and a
/// model that is not listed has no price instead of a guessed one.
/// </summary>
public static partial class TokenCostPricing
{
    /// <summary>The day the rates were compared with the two pages below.</summary>
    public const string CheckedAt = "2026-11-24";

    public const string OpenAIUrl = "https://developers.openai.com/api/docs/pricing";
    public const string AnthropicUrl = "https://platform.claude.com/docs/en/about-claude/pricing";

    private const double TokensPerRate = 1_000_000;
    private const double LongContextThreshold = 272_000;
    private const double LongContextInputMultiplier = 2.0;
    private const double LongContextOutputMultiplier = 1.5;
    private const double ShortWriteMultiplier = 1.25;
    private const double ClaudeLongWriteMultiplier = 2.0;
    private const double OtherLongWriteMultiplier = 2.5;
    private const string PromotionalModel = "gpt-5.6-sol";

    /// <summary>The published promotion ends here and its next price is not known.</summary>
    private static readonly DateTimeOffset PromotionEnd = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    // US dollars per million tokens.
    private static readonly FrozenDictionary<string, Rate> Rates = new Dictionary<string, Rate>
    {
        ["gpt-6.2-astra"] = new(8, 40, 0.4, HasLongContextRate: true),
        ["gpt-6.2-sol"] = new(2, 10, 0.1, HasLongContextRate: true),
        ["gpt-6-astra"] = new(10, 50, 1, HasLongContextRate: true),
        ["gpt-6.1-sol"] = new(2, 10, 0.1, HasLongContextRate: true),
        [PromotionalModel] = new(4, 20, 0.4, HasLongContextRate: true),
        ["gpt-5.3-codex"] = new(1.75, 14, 0.175),
        ["claude-fable-5-2"] = new(8, 40, 0.2),
        ["claude-mythos-5-2"] = new(8, 40, 0.2),
        ["claude-opus-5-5"] = new(4, 20, 0.2),
        ["claude-sonnet-5-5"] = new(2, 10, 0.1),
        ["claude-fable-5-1"] = new(10, 50, 0.25),
        ["claude-mythos-5-1"] = new(10, 50, 0.25),
        ["claude-fable-5"] = new(10, 50, 1),
        ["claude-mythos-5"] = new(10, 50, 1),
        ["claude-opus-5"] = new(5, 25, 0.5),
        ["claude-opus-4-8"] = new(5, 25, 0.5),
        ["claude-opus-4-7"] = new(5, 25, 0.5),
        ["claude-opus-4-6"] = new(5, 25, 0.5),
        ["claude-sonnet-5"] = new(2, 10, 0.2),
        ["claude-sonnet-4-6"] = new(3, 15, 0.3),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The cost of one request in US dollars, or null when it cannot be known.</summary>
    /// <param name="at">When the request was made, because a promotional price can end.</param>
    public static double? Cost(string? model, PricedTokenCounts? counts, DateTimeOffset at)
    {
        if (model is null || counts is null || HasNegativeCount(counts))
        {
            return null;
        }

        var key = RateKey(model);
        if ((key == PromotionalModel && at >= PromotionEnd) || !Rates.TryGetValue(key, out var rate))
        {
            return null;
        }

        var isLongContext = rate.HasLongContextRate && counts.Prompt > LongContextThreshold;
        var longWriteMultiplier = key.StartsWith("claude-", StringComparison.Ordinal)
            ? ClaudeLongWriteMultiplier
            : OtherLongWriteMultiplier;
        var inputCost = (counts.Input * rate.Input)
            + (counts.CacheRead * rate.CacheRead)
            + (counts.CacheWriteShort * rate.Input * ShortWriteMultiplier)
            + (counts.CacheWriteLong * rate.Input * longWriteMultiplier);
        var outputCost = counts.Output * rate.Output;
        return ((inputCost * (isLongContext ? LongContextInputMultiplier : 1))
                + (outputCost * (isLongContext ? LongContextOutputMultiplier : 1)))
            / TokensPerRate;
    }

    private static string RateKey(string model)
    {
        var undated = ReleaseDateSuffix().Replace(model, string.Empty);
        return undated == "gpt-5.6" ? PromotionalModel : undated;
    }

    private static bool HasNegativeCount(PricedTokenCounts counts) =>
        counts.Input < 0
        || counts.Output < 0
        || counts.CacheRead < 0
        || counts.CacheWriteShort < 0
        || counts.CacheWriteLong < 0;

    [GeneratedRegex(@"-[0-9]{4}-?[0-9]{2}-?[0-9]{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseDateSuffix();

    private readonly record struct Rate(
        double Input,
        double Output,
        double CacheRead,
        bool HasLongContextRate = false);
}
