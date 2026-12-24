using System.Buffers;
using System.Globalization;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>Finds pets the user made, one folder per pet below <c>pets</c> or <c>avatars</c>.</summary>
public static class CodexPetFolder
{
    private const int MaximumManifestBytes = 64 * 1024;
    private const int MaximumIdLength = 128;

    private static readonly SearchValues<char> ForbiddenCharacters = SearchValues.Create(
        [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '\0', '\n', '\r', '\u0085', '\u2028', '\u2029']);

    private static readonly HashSet<string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    /// <summary>
    /// True for an id that names exactly one folder. Windows drops trailing dots and spaces and
    /// gives device names a special meaning, so those are refused as well.
    /// </summary>
    public static bool IsSafeId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return id.Length > 0
            && new StringInfo(id).LengthInTextElements <= MaximumIdLength
            && id is not ("." or "..")
            && id[^1] is not ('.' or ' ')
            && !id.AsSpan().ContainsAny(ForbiddenCharacters)
            && !DeviceNames.Contains(id.Split('.')[0].TrimEnd());
    }

    /// <summary>Null when there is no such pet or any of its files leaves its folder.</summary>
    /// <param name="root">The folder that holds the pet folders.</param>
    /// <param name="id">The pet id without its <c>custom:</c> prefix.</param>
    /// <param name="manifestName">File name of the manifest.</param>
    public static CodexPetSource? Find(string root, string id, string manifestName)
    {
        if (!IsSafeId(id))
        {
            return null;
        }

        var directory = Path.Combine(root, id);
        var manifestPath = Path.Combine(directory, manifestName);
        if (!IsContained(manifestPath, directory, root)
            || CodexPetFile.RegularFile(manifestPath) is not { } manifestFile
            || CodexPetFile.Read(manifestPath, MaximumManifestBytes) is not { } json
            || CodexPetManifest.Parse(json) is not { } manifest)
        {
            return null;
        }

        var sheetPath = Path.GetFullPath(Path.Combine(directory, manifest.SheetPath));
        if (!IsContained(sheetPath, directory, root)
            || CodexPetFile.RegularFile(sheetPath) is not { Length: >= 1 and <= CodexPetSource.MaximumBytes } sheet)
        {
            return null;
        }

        return new CodexPetSource(
            manifest.DisplayName ?? id,
            manifest.Rows,
            sheetPath,
            Offset: 0,
            (int)sheet.Length,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{sheetPath}|{sheet.Length}|{sheet.LastWriteTimeUtc.Ticks}|{manifestFile.LastWriteTimeUtc.Ticks}"));
    }

    private static bool IsContained(string path, string directory, string root) =>
        PathContainment.IsInside(path, root) && PathContainment.IsInside(path, directory);
}
