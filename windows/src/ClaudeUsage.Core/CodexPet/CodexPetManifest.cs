using System.Globalization;
using System.Text.Json;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>What <c>pet.json</c> says about a pet the user made.</summary>
/// <param name="DisplayName">Null when the manifest has no usable name.</param>
/// <param name="Rows">Number of sheet rows for the declared version.</param>
/// <param name="SheetPath">Relative path with forward slashes, checked only as text.</param>
internal sealed record CodexPetManifest(string? DisplayName, int Rows, string SheetPath)
{
    private const int MaximumNameLength = 80;
    private const string DefaultSheetPath = "spritesheet.webp";

    /// <summary>Null when the manifest is broken, too new, or points at a forbidden path.</summary>
    public static CodexPetManifest? Parse(byte[] json)
    {
        using var document = CodexPetFile.ParseObject(json);
        if (document is null || RowsFor(Version(document.RootElement)) is not { } rows)
        {
            return null;
        }

        var sheetPath = Text(document.RootElement, "spritesheetPath") ?? DefaultSheetPath;
        return IsRelative(sheetPath)
            ? new CodexPetManifest(Shorten(Text(document.RootElement, "displayName")), rows, sheetPath)
            : null;
    }

    private static int? RowsFor(double version) => version switch
    {
        1 => 9,
        2 => 11,
        _ => null,
    };

    private static double Version(JsonElement manifest) =>
        manifest.TryGetProperty("spriteVersionNumber", out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var number)
        && double.IsInteger(number)
            ? number
            : 1;

    private static bool IsRelative(string path) =>
        path.Length > 0 && path[0] != '/' && path.IndexOfAny(['\\', ':', '\0']) < 0;

    private static string? Shorten(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var text = new StringInfo(name);
        return text.LengthInTextElements > MaximumNameLength
            ? text.SubstringByTextElements(0, MaximumNameLength)
            : name;
    }

    private static string? Text(JsonElement manifest, string name) =>
        manifest.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
