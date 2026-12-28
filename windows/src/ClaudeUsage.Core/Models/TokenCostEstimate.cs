using System.Globalization;

namespace ClaudeUsage.Core.Models;

/// <summary>
/// Today's local token cost at Standard API rates. Requests whose model or token split is
/// unknown are counted in <see cref="UnpricedRecords"/> and never shown as zero cost.
/// </summary>
public sealed record TokenCostEstimate(
    DateTimeOffset UpdatedAt,
    double Usd = 0,
    int PricedRecords = 0,
    int UnpricedRecords = 0,
    bool IncompleteScan = false)
{
    public const string Unknown = "—";

    public double? AvailableUsd => PricedRecords > 0 ? Usd : null;

    /// <summary>An estimate expires at local midnight.</summary>
    public TokenCostEstimate? Current(DateTimeOffset now, TimeZoneInfo? timeZone = null) =>
        LocalDay.Of(UpdatedAt, timeZone) == LocalDay.Of(now, timeZone) ? this : null;

    public TokenCostEstimate Include(double? cost) =>
        cost is { } value && double.IsFinite(value) && value >= 0
            ? this with { Usd = Usd + value, PricedRecords = PricedRecords + 1 }
            : this with { UnpricedRecords = UnpricedRecords + 1 };

    /// <summary>US dollars in en-US form, whatever the app language is.</summary>
    public static string Display(double? value) => value switch
    {
        null => Unknown,
        > 0 and < 0.01 => "< $0.01",
        _ => "≈ $" + value.Value.ToString("#,##0.00", CultureInfo.InvariantCulture),
    };
}
