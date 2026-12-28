using System.Globalization;
using System.IO;
using System.Text.Json;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// The shared string table. Keys and wording come from the macOS app's
/// <c>Localization.swift</c>, so both platforms stay in step; only text that names a
/// macOS concept is reworded. XAML reads the same entries as <c>{DynamicResource L.key}</c>.
/// </summary>
public static class L10n
{
    /// <summary>Prefix of every entry when it is published as a WPF resource.</summary>
    public const string ResourcePrefix = "L.";

    private const string ResourceName = "ClaudeUsage.Windows.Resources.Localization.strings.json";

    private static readonly Lazy<IReadOnlyDictionary<string, Entry>> Table = new(LoadTable);

    public static IEnumerable<string> Keys => Table.Value.Keys;

    public static bool Contains(string key) => Table.Value.ContainsKey(key);

    /// <summary>Returns the key itself when it is unknown, exactly as the macOS table does.</summary>
    public static string T(string key, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!Table.Value.TryGetValue(key, out var entry))
        {
            return key;
        }

        return language == AppLanguage.Korean ? entry.Korean : entry.English;
    }

    public static string Format(string key, AppLanguage language, params object?[] arguments) =>
        string.Format(Culture(language), T(key, language), arguments);

    /// <summary>Numbers and dates follow the app language, not the Windows display language.</summary>
    public static CultureInfo Culture(AppLanguage language) =>
        CultureInfo.GetCultureInfo(language == AppLanguage.Korean ? "ko-KR" : "en-US");

    private static IReadOnlyDictionary<string, Entry> LoadTable()
    {
        using var stream = typeof(L10n).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource {ResourceName}.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().ToDictionary(
            property => property.Name,
            property => new Entry(
                ReadLanguage(property, "ko"),
                ReadLanguage(property, "en")),
            StringComparer.Ordinal);
    }

    private static string ReadLanguage(JsonProperty property, string language) =>
        property.Value.GetProperty(language).GetString()
        ?? throw new InvalidDataException($"String {property.Name} has no {language} text.");

    private sealed record Entry(string Korean, string English);
}
