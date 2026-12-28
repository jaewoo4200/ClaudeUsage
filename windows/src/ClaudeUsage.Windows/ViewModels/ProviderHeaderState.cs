using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>What the header above a provider's rows says.</summary>
/// <param name="Status">Empty in the widgets for Claude and Codex, which show no status text.</param>
/// <param name="Plan">Null while nothing is loaded. Gemini keeps it with an older reading.</param>
public sealed record ProviderHeaderState(string Name, string Status, bool IsLoaded, string? Plan)
{
    public static ProviderHeaderState From(UsageStore store, UsageProvider provider, MetricDensity density)
    {
        ArgumentNullException.ThrowIfNull(store);
        var isGemini = provider == UsageProvider.Gemini;
        return new ProviderHeaderState(
            NameOf(provider),
            isGemini ? store.GeminiStatusText : density == MetricDensity.Regular ? StatusText(store, provider) : string.Empty,
            store.StatusOf(provider) == ProviderStatus.Loaded,
            store.PlanDisplayName(provider));
    }

    public static string NameOf(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => "Claude",
        UsageProvider.Codex => "Codex",
        UsageProvider.Gemini => "Gemini",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    private static string StatusText(UsageStore store, UsageProvider provider)
    {
        var isClaude = provider == UsageProvider.Claude;
        var key = store.StatusOf(provider) switch
        {
            ProviderStatus.Loaded => isClaude ? "logged_in" : "connected_automatically",
            ProviderStatus.Loading => "loading",
            ProviderStatus.NeedsLogin or ProviderStatus.Unavailable =>
                isClaude ? "login_required" : "openai_not_connected",
            _ => "load_failed",
        };
        return L10n.T(key, store.Settings.Language);
    }
}
