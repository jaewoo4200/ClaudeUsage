using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

public enum ProviderStatus
{
    /// <summary>Claude or Gemini has no saved session.</summary>
    NeedsLogin,

    /// <summary>Codex is not installed or not signed in on this PC.</summary>
    Unavailable,

    Loading,
    Loaded,

    /// <summary>Gemini only: the saved session expired and is being renewed.</summary>
    Reconnecting,

    /// <summary>Gemini only: the last refresh failed and an older reading is still shown.</summary>
    Stale,

    Error,
}

/// <summary>
/// A message kept as a string-table key, so it follows a later language change.
/// <paramref name="Detail"/> is appended as is (for example the network error text).
/// </summary>
public sealed record LocalizedMessage(string Key, string? Detail = null)
{
    public string Text(AppLanguage language) => L10n.T(Key, language) + Detail;
}

/// <summary>What the app currently knows about one provider. Instances never change.</summary>
public sealed record ProviderState<TUsage>(
    ProviderStatus Status,
    TUsage? Usage = null,
    LocalizedMessage? Message = null,
    bool LoginRequired = false)
    where TUsage : class
{
    public bool IsLoaded => Status == ProviderStatus.Loaded;

    public static ProviderState<TUsage> NeedsLogin { get; } = new(ProviderStatus.NeedsLogin);

    public static ProviderState<TUsage> Unavailable { get; } = new(ProviderStatus.Unavailable);

    public static ProviderState<TUsage> Loading { get; } = new(ProviderStatus.Loading);

    public static ProviderState<TUsage> Loaded(TUsage usage) => new(ProviderStatus.Loaded, usage);

    public static ProviderState<TUsage> Failed(LocalizedMessage message) =>
        new(ProviderStatus.Error, Message: message);
}
