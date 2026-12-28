using System.Globalization;

namespace ClaudeUsage.Core.Models;

/// <summary>What the small line under a companion's message says.</summary>
public enum CompanionDetailKind
{
    NoHistory,
    Pressure,
    Rate,
    Tokens,
}

/// <param name="Kind">Which sentence to use.</param>
/// <param name="Value">A percentage, or null for the other kinds.</param>
/// <param name="Tokens">The shortened token count of <see cref="CompanionDetailKind.Tokens"/>.</param>
public readonly record struct CompanionDetail(
    CompanionDetailKind Kind,
    double? Value = null,
    string? Tokens = null);

/// <summary>Chooses the words of a companion. It returns string keys, not finished text.</summary>
public static class CompanionText
{
    private const int MessagesPerMood = 3;
    private const double SecondsPerMessage = 300;
    private const double SmallestVisibleRate = 0.1;
    private const double LargestExactValue = 1e12;
    private const string NameInMessages = "Mimo";

    public static string TitleKey(PetMood mood) => $"pet_mood_{Id(mood)}";

    /// <summary>
    /// Three messages per mood take turns, five minutes each. The order of <see cref="PetMood"/>
    /// shifts the turn, so a change of mood rarely repeats the same position.
    /// </summary>
    public static int MessageIndex(PetMood mood, DateTimeOffset now)
    {
        var bucket = (long)(now.ToUnixTimeMilliseconds() / 1000d / SecondsPerMessage);
        return (int)((bucket + (int)mood) % MessagesPerMood);
    }

    public static string MessageKey(PetMood mood, DateTimeOffset now) =>
        MessageIndex(mood, now) switch
        {
            0 => $"pet_message_{Id(mood)}",
            var index => $"pet_message_{Id(mood)}_alt{index}",
        };

    /// <summary>The messages are written for Mimo. Every other companion speaks in its own name.</summary>
    public static string InTheNameOf(CompanionKind companion, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message.Replace(NameInMessages, companion.DisplayName(), StringComparison.Ordinal);
    }

    public static CompanionDetail Detail(double? pressure, UsageTrend trend)
    {
        ArgumentNullException.ThrowIfNull(trend);
        if (trend.RecentTokenDelta is { } tokens and > 0)
        {
            return new CompanionDetail(CompanionDetailKind.Tokens, Tokens: CompactTokens(tokens));
        }

        if (trend.PercentPerHour is { } rate and > SmallestVisibleRate)
        {
            return new CompanionDetail(CompanionDetailKind.Rate, RoundHalfToEven(rate, 1));
        }

        return pressure is { } percent
            ? new CompanionDetail(CompanionDetailKind.Pressure, RoundHalfToEven(percent, 0))
            : new CompanionDetail(CompanionDetailKind.NoHistory);
    }

    public static string CompactTokens(long tokens) => tokens switch
    {
        >= 1_000_000_000 => OneDecimal(tokens / 1_000_000_000d) + "B",
        >= 1_000_000 => OneDecimal(tokens / 1_000_000d) + "M",
        >= 1_000 => OneDecimal(tokens / 1_000d) + "K",
        _ => tokens.ToString(CultureInfo.InvariantCulture),
    };

    private static string OneDecimal(double value) =>
        RoundHalfToEven(value, 1).ToString("0.0", CultureInfo.InvariantCulture);

    // The macOS texts come from printf, which rounds the exact binary value and exact halves to
    // even. .NET's custom formats round halves up, so the value is rounded before formatting.
    private static double RoundHalfToEven(double value, int digits) =>
        double.IsFinite(value) && Math.Abs(value) < LargestExactValue
            ? (double)Math.Round(ExactDecimal(value), digits, MidpointRounding.ToEven)
            : value;

    // A cast to decimal keeps only 15 digits, which would turn 0.34999999999999998 into 0.35.
    private static decimal ExactDecimal(double value) =>
        decimal.Parse(value.ToString("F20", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static string Id(PetMood mood) => mood.ToString().ToLowerInvariant();
}
