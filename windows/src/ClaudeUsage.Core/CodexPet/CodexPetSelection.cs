using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>Reads which pet the user picked in the Codex app. Nothing is ever written.</summary>
public static class CodexPetSelection
{
    public const string ConfigFileName = "config.toml";
    public const string StateFileName = ".codex-global-state.json";
    public const string CustomPrefix = "custom:";

    private const int MaximumConfigBytes = 2 * 1024 * 1024;
    private const int MaximumStateBytes = 16 * 1024 * 1024;
    private const string AtomStateKey = "electron-persisted-atom-state";
    private const string SelectedKey = "selected-avatar-id";
    private const string MigratedPetsKey = "migrated-cloud-pet-ids-v1";

    private static readonly char[] LineEnds = ['\n', '\r', '\v', '\f', '\u0085', '\u2028', '\u2029'];
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);

    // Linear matching: the line comes from a file this app does not control.
    private static readonly Regex SelectedLine = new(
        """^\s*["']?selected-avatar-id["']?\s*=\s*("(?:[^"\\]|\\.)*"|'[^']*')\s*(?:#.*)?$""",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    /// <summary>The chosen pet id from the config file, else from the app state, else null.</summary>
    public static string? SelectedId(string home)
    {
        if (ReadConfig(home) is { } config && SelectedIdInConfig(config) is { } id)
        {
            return id;
        }

        using var state = ReadState(home);
        return state is null
            ? null
            : Text(Property(Property(state.RootElement, AtomStateKey), SelectedKey))
                ?? Text(Property(state.RootElement, SelectedKey));
    }

    /// <summary>Looks only inside the <c>[desktop]</c> table and only at quoted values.</summary>
    public static string? SelectedIdInConfig(string config)
    {
        ArgumentNullException.ThrowIfNull(config);
        var isDesktop = false;
        foreach (var rawLine in config.Split(LineEnds, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.StartsWith('['))
            {
                isDesktop = line.Split('#', 2)[0].TrimEnd() == "[desktop]";
                continue;
            }

            if (isDesktop && SelectedLine.Match(line) is { Success: true } match)
            {
                return Unquote(match.Groups[1].Value);
            }
        }

        return null;
    }

    /// <summary>
    /// The local copy of a pet that is stored in the cloud. Null when there is none, or when the
    /// accounts on this PC disagree about which one it is.
    /// </summary>
    public static string? LocalId(string cloudId, string home)
    {
        using var state = ReadState(home);
        return state is null ? null : LocalId(cloudId, state.RootElement);
    }

    public static string? LocalId(string cloudId, JsonElement state)
    {
        var atoms = Property(state, AtomStateKey) is { ValueKind: JsonValueKind.Object } nested ? nested : state;
        if (Property(atoms, MigratedPetsKey) is not { ValueKind: JsonValueKind.Object } accounts)
        {
            return null;
        }

        var matches = accounts.EnumerateObject()
            .Select(account => account.Value)
            .Where(IsTextMap)
            .SelectMany(account => account.EnumerateObject())
            .Where(pet => pet.Name.StartsWith(CustomPrefix, StringComparison.Ordinal)
                && pet.Value.ValueEquals(cloudId))
            .Select(pet => pet.Name)
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static bool IsTextMap(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && element.EnumerateObject().All(property => property.Value.ValueKind == JsonValueKind.String);

    private static string? Unquote(string value)
    {
        if (value[0] == '\'')
        {
            return value[1..^1];
        }

        try
        {
            return JsonSerializer.Deserialize<string>(value);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadConfig(string home)
    {
        if (CodexPetFile.Read(Path.Combine(home, ConfigFileName), MaximumConfigBytes) is not { } bytes)
        {
            return null;
        }

        try
        {
            return StrictUtf8.GetString(CodexPetFile.WithoutByteOrderMark(bytes).Span);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static JsonDocument? ReadState(string home) =>
        CodexPetFile.Read(Path.Combine(home, StateFileName), MaximumStateBytes) is { } bytes
            ? CodexPetFile.ParseObject(bytes)
            : null;

    private static JsonElement? Property(JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } parent && parent.TryGetProperty(name, out var value)
            ? value
            : null;

    private static string? Text(JsonElement? element) =>
        element is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;
}
