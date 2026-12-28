using System.Globalization;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// The four figures above the chart. Numbers are written like C's <c>%.0f</c> and <c>%+.1f</c>:
/// halves round to even, no digit grouping and always a decimal point.
/// </summary>
internal sealed record UsageHistorySummary(double? Peak, double? Change, int SampleCount, int ResetCount)
{
    private static readonly double ResetDropThreshold = new UsageHistoryOptions().ResetDropThreshold;

    public string PeakText => Peak is { } peak
        ? peak.ToString("F0", CultureInfo.InvariantCulture) + "%"
        : UsageStore.UnknownValue;

    public string ChangeText => Change is { } change
        ? (change < 0 ? string.Empty : "+") + change.ToString("F1", CultureInfo.InvariantCulture) + "%p"
        : UsageStore.UnknownValue;

    public string SampleCountText => SampleCount.ToString(CultureInfo.InvariantCulture);

    public string ResetCountText => ResetCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>The sample count covers every service; the other figures follow the scope.</summary>
    public static UsageHistorySummary For(
        IReadOnlyList<UsageHistorySample> samples,
        UsageHistoryProviderScope scope)
    {
        var pressures = samples.Select(sample => Pressure(sample, scope)).ToArray();
        var known = pressures.OfType<double>().ToArray();
        return new UsageHistorySummary(
            known.Length == 0 ? null : known.Max(),
            known.Length > 1 ? known[^1] - known[0] : null,
            samples.Count,
            CountResets(pressures));
    }

    /// <summary>The highest limit in one sample, never a sum or an average.</summary>
    internal static double? Pressure(UsageHistorySample sample, UsageHistoryProviderScope scope) =>
        sample.Snapshot.PressureSources
            .FirstOrDefault(source => scope.Includes(source.Provider))?
            .Utilization;

    private static int CountResets(double?[] pressures) => pressures
        .Zip(pressures.Skip(1))
        .Count(pair => pair.First - pair.Second >= ResetDropThreshold);
}
