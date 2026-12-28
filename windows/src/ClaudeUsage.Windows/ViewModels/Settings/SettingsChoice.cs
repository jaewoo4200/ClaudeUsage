using System.ComponentModel;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>
/// One value the user can pick. The object stays the same when the language changes, so a list keeps
/// its selection, its focus and its place on the page.
/// </summary>
/// <param name="value">The value that is stored.</param>
/// <param name="settings">Supplies the language.</param>
/// <param name="label">Reads the name in a language.</param>
/// <param name="description">Reads the longer explanation in a language.</param>
public sealed class SettingsChoice<T>(
    T value,
    AppSettings settings,
    Func<AppLanguage, string> label,
    Func<AppLanguage, string>? description = null) : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs EveryProperty = new(string.Empty);

    public event PropertyChangedEventHandler? PropertyChanged;

    public T Value { get; } = value;

    public string Label => label(settings.Language);

    public string Description => description?.Invoke(settings.Language) ?? string.Empty;

    public void NotifyLanguageChanged() => PropertyChanged?.Invoke(this, EveryProperty);
}

internal static class SettingsChoices
{
    /// <summary>One choice per value of <typeparamref name="T"/>, in the order of the enumeration.</summary>
    /// <param name="settings">Supplies the language.</param>
    /// <param name="labelKey">String table key of the name.</param>
    /// <param name="descriptionKey">String table key of the explanation.</param>
    public static IReadOnlyList<SettingsChoice<T>> All<T>(
        AppSettings settings,
        Func<T, string> labelKey,
        Func<T, string>? descriptionKey = null)
        where T : struct, Enum =>
        [
            .. Enum.GetValues<T>().Select(value => new SettingsChoice<T>(
                value,
                settings,
                language => L10n.T(labelKey(value), language),
                descriptionKey is null ? null : language => L10n.T(descriptionKey(value), language))),
        ];
}
