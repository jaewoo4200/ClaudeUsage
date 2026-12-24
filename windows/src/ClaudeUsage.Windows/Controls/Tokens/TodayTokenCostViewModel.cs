using ClaudeUsage.Core.Cost;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>One tool's cost. The note says what the amount leaves out, if anything.</summary>
public sealed record TodayTokenCostRow(string Name, string Amount, string? PartialNote)
{
    public string AccessibleName => PartialNote is null
        ? $"{Name}, {Amount}"
        : $"{Name}, {Amount}, {PartialNote}";
}

/// <summary>Everything the cost section shows, at one moment.</summary>
public sealed record TodayTokenCostViewModel(
    string Total,
    IReadOnlyList<TodayTokenCostRow> Rows,
    string Coverage,
    string PriceDate)
{
    /// <summary>
    /// A provider takes part when the surface includes it and the user shows it. With history off
    /// the rows stay, without amounts.
    /// </summary>
    public static TodayTokenCostViewModel From(
        UsageStore store,
        bool includesClaude = true,
        bool includesCodex = true)
    {
        ArgumentNullException.ThrowIfNull(store);
        var settings = store.Settings;
        var isEnabled = settings.UsageHistoryEnabled;
        (string Name, TokenCostEstimate? Estimate)[] shown =
        [
            .. includesCodex && settings.CodexVisible
                ? [("Codex", isEnabled ? store.CodexCostToday : null)]
                : Array.Empty<(string, TokenCostEstimate?)>(),
            .. includesClaude && settings.ClaudeVisible
                ? [("Claude Code", isEnabled ? store.ClaudeCostToday : null)]
                : Array.Empty<(string, TokenCostEstimate?)>(),
        ];
        return new TodayTokenCostViewModel(
            TokenCostEstimate.Display(Sum(shown.Select(row => row.Estimate?.AvailableUsd))),
            [.. shown.Select(row => Row(row.Name, row.Estimate, settings.Language))],
            L10n.T(isEnabled ? "today_cost_coverage" : "today_cost_disabled", settings.Language),
            L10n.Format("today_cost_price_date", settings.Language, TokenCostPricing.CheckedAt));
    }

    private static TodayTokenCostRow Row(string name, TokenCostEstimate? estimate, AppLanguage language) => new(
        name,
        TokenCostEstimate.Display(estimate?.AvailableUsd),
        estimate is { UnpricedRecords: > 0 } or { IncompleteScan: true }
            ? L10n.Format("today_cost_partial", language, estimate.PricedRecords, estimate.UnpricedRecords)
            : null);

    private static double? Sum(IEnumerable<double?> amounts)
    {
        var known = amounts.OfType<double>().ToArray();
        return known.Length > 0 ? known.Sum() : null;
    }
}
