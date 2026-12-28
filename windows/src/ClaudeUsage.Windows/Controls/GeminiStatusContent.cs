using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls;

/// <summary>What the Gemini status views read and what their buttons start.</summary>
public sealed record GeminiStatusContext(UsageStore Store, IGeminiConnection Connection, IAppActions Actions);

/// <summary>The lines of the Gemini status block for one state. A null line is left out.</summary>
/// <param name="IsBusy">Shows the spinner and nothing else.</param>
/// <param name="Glyph">The mark in front of the headline.</param>
/// <param name="Headline">Reconnecting, or an older reading.</param>
/// <param name="HeadlineHelp">Tooltip of the headline.</param>
/// <param name="Updated">When the shown reading was taken.</param>
/// <param name="Detail">Why the older reading is still shown, in small print.</param>
/// <param name="Error">Why there is no reading.</param>
/// <param name="CanConnect">Offers the connection window.</param>
internal sealed record GeminiStatusContent(
    bool IsBusy = false,
    ConnectionGlyphKind? Glyph = null,
    string? Headline = null,
    string? HeadlineHelp = null,
    string? Updated = null,
    string? Detail = null,
    string? Error = null,
    bool CanConnect = false)
{
    internal static readonly GeminiStatusContent Empty = new();

    internal static GeminiStatusContent From(UsageStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var language = store.Settings.Language;
        var message = store.ErrorTextOf(UsageProvider.Gemini);
        return store.Gemini.Status switch
        {
            ProviderStatus.Loaded => Empty,
            ProviderStatus.Loading => new(IsBusy: true),
            ProviderStatus.Reconnecting => new(
                Glyph: ConnectionGlyphKind.Sync,
                Headline: L10n.T("gemini_reconnecting", language),
                Updated: store.GeminiUpdatedText),
            ProviderStatus.Stale => new(
                Glyph: ConnectionGlyphKind.ClockAlert,
                Headline: L10n.T("gemini_stale", language),
                HeadlineHelp: message,
                Updated: store.GeminiUpdatedText,
                Detail: message,
                CanConnect: store.Gemini.LoginRequired),
            ProviderStatus.Error => new(Error: message, CanConnect: true),
            _ => new(CanConnect: true),
        };
    }

    /// <summary>The mark of the small status button in the widget.</summary>
    internal static ConnectionGlyphKind ButtonGlyph(ProviderStatus status) => status switch
    {
        ProviderStatus.Loaded => ConnectionGlyphKind.Dot,
        ProviderStatus.Loading or ProviderStatus.Reconnecting => ConnectionGlyphKind.Sync,
        ProviderStatus.Stale or ProviderStatus.Error => ConnectionGlyphKind.Alert,
        _ => ConnectionGlyphKind.Link,
    };
}
