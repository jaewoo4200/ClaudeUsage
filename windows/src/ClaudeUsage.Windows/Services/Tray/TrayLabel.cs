using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Services.Tray;

internal enum TrayTextTone
{
    Normal,
    Warning,
    Danger,

    /// <summary>There is no number to show.</summary>
    Muted,
}

internal enum TrayTextWeight
{
    SemiBold,
    Bold,
    Heavy,
}

/// <summary>What one tray icon shows.</summary>
/// <param name="Text">A percentage without its sign, or "…", "!" or "—".</param>
internal sealed record TrayIconContent(
    UsageProvider Provider,
    string Text,
    TrayTextTone Tone,
    TrayTextWeight Weight);

/// <summary>
/// The macOS menu bar label, split into one square icon per visible provider because the
/// notification area has no room for text. The tooltip holds the whole label.
/// </summary>
internal sealed record TrayLabel(IReadOnlyList<TrayIconContent> Icons, string Tooltip)
{
    private const string Failed = "!";

    public static TrayLabel From(UsageStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var weight = WeightOf(store);
        var providers = store.Settings.VisibleProviders;
        return new TrayLabel(
            [.. providers.Select(provider => IconOf(store, provider, weight))],
            string.Join(", ", providers.Select(provider =>
                $"{ProviderHeaderState.NameOf(provider)} {store.MenuValue(provider)}")));
    }

    private static TrayIconContent IconOf(UsageStore store, UsageProvider provider, TrayTextWeight weight)
    {
        var text = store.MenuValue(provider).TrimEnd('%');
        var tone = store.PrimaryUtilization(provider) is { } utilization
            ? UsageLevels.Of(utilization) switch
            {
                UsageLevel.Danger => TrayTextTone.Danger,
                UsageLevel.Warning => TrayTextTone.Warning,
                _ => TrayTextTone.Normal,
            }
            : text == Failed ? TrayTextTone.Danger : TrayTextTone.Muted;
        return new TrayIconContent(provider, text, tone, weight);
    }

    /// <summary>The highest reading makes every number bolder, so a high one is noticed sooner.</summary>
    private static TrayTextWeight WeightOf(UsageStore store) =>
        !store.HasAnyLoadedProvider
            ? TrayTextWeight.SemiBold
            : UsageLevels.Of(store.HighestPrimaryUtilization) switch
            {
                UsageLevel.Danger => TrayTextWeight.Heavy,
                UsageLevel.Warning => TrayTextWeight.Bold,
                _ => TrayTextWeight.SemiBold,
            };
}
