using System.Globalization;

namespace ClaudeUsage.Core.Models;

/// <summary>Short token counts such as <c>2.9M</c>, written the same way in every language.</summary>
public static class TokenCountFormatter
{
    private const double Thousand = 1_000;
    private const double Million = 1_000_000;
    private const double Billion = 1_000_000_000;

    public static string Compact(long tokens) => tokens switch
    {
        >= (long)Billion => OneDecimal(tokens / Billion) + "B",
        >= (long)Million => OneDecimal(tokens / Million) + "M",
        >= (long)Thousand => OneDecimal(tokens / Thousand) + "K",
        _ => tokens.ToString(CultureInfo.InvariantCulture),
    };

    // An exact tie goes to the even digit, as "%.1f" does on macOS: 1.25 is 1.2. Only x.25 and
    // x.75 are exact ties in binary, and x.75 becomes x.8 under either rule.
    private static string OneDecimal(double value)
    {
        var whole = Math.Floor(value);
        return (value - whole == 0.25 ? whole + 0.2 : value).ToString("F1", CultureInfo.InvariantCulture);
    }
}
