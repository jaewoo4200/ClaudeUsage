using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>
/// The pet sheets inside one version of an ASAR archive of the Codex desktop app. Only the file
/// list and a few bytes per sheet are read; the archive itself can be hundreds of megabytes.
/// </summary>
internal sealed class CodexPetArchive
{
    private const string SheetMarker = "-spritesheet-";
    private const int PrefixLength = 16;
    private const int DataStartOverhead = 8;
    private const int MaximumHeaderBytes = 32 * 1024 * 1024;

    private readonly string _path;
    private readonly string _stamp;
    private readonly IReadOnlyList<Entry> _sheets;
    private readonly Dictionary<string, CodexPetSource?> _sources = new(StringComparer.Ordinal);

    private CodexPetArchive(string path, string stamp, IReadOnlyList<Entry> sheets)
    {
        _path = path;
        _stamp = stamp;
        _sheets = sheets;
    }

    /// <summary>
    /// Returns <paramref name="previous"/> while the archive is unchanged, also when it holds no
    /// pets, so a missing pet does not cost another read of the file list. Null when the archive
    /// is missing or cannot be read right now.
    /// </summary>
    public static CodexPetArchive? Open(string path, CodexPetArchive? previous)
    {
        if (CodexPetFile.RegularFile(path) is not { } file)
        {
            return null;
        }

        var stamp = string.Create(
            CultureInfo.InvariantCulture,
            $"{path}|{file.LastWriteTimeUtc.Ticks}|{file.Length}");
        if (previous?._stamp == stamp)
        {
            return previous;
        }

        try
        {
            return new CodexPetArchive(path, stamp, ReadSheets(path));
        }
        catch (Exception exception) when (CodexPetFile.IsUnreadable(exception))
        {
            return null;
        }
    }

    /// <summary>
    /// The first sheet of the pet, by name, that has a supported size. The desktop app also ships
    /// a one-row strip per pet, which is skipped here.
    /// </summary>
    public CodexPetSource? Find(string id)
    {
        if (_sources.TryGetValue(id, out var known))
        {
            return known;
        }

        try
        {
            var source = Select(id);
            _sources[id] = source;
            return source;
        }
        catch (Exception exception) when (CodexPetFile.IsUnreadable(exception))
        {
            return null;
        }
    }

    private static Entry[] ReadSheets(string path)
    {
        using var stream = CodexPetFile.Open(path);
        return ReadHeader(stream) is { } header ? SheetEntries(header, stream.Length) : [];
    }

    private static Header? ReadHeader(Stream stream)
    {
        Span<byte> prefix = stackalloc byte[PrefixLength];
        if (stream.ReadAtLeast(prefix, PrefixLength, throwOnEndOfStream: false) < PrefixLength)
        {
            return null;
        }

        var headerLength = BinaryPrimitives.ReadUInt32LittleEndian(prefix[4..]);
        var jsonLength = BinaryPrimitives.ReadUInt32LittleEndian(prefix[12..]);
        if (jsonLength == 0 || headerLength > MaximumHeaderBytes || headerLength < jsonLength + 8L)
        {
            return null;
        }

        var json = new byte[jsonLength];
        return stream.ReadAtLeast(json, json.Length, throwOnEndOfStream: false) == json.Length
            ? new Header(json, DataStartOverhead + (long)headerLength)
            : null;
    }

    private static Entry[] SheetEntries(Header header, long archiveLength)
    {
        using var document = CodexPetFile.ParseObject(header.Json);
        if (document is null || Assets(document.RootElement) is not { } assets)
        {
            return [];
        }

        return [.. assets.EnumerateObject()
            .Where(file => IsSheetName(file.Name))
            .Select(file => ToEntry(file, header.DataStart, archiveLength))
            .OfType<Entry>()
            .OrderBy(entry => entry.Name, StringComparer.Ordinal)];
    }

    private static JsonElement? Assets(JsonElement root)
    {
        var current = root;
        foreach (var name in (string[])["files", "webview", "files", "assets", "files"])
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out current))
            {
                return null;
            }
        }

        return current.ValueKind == JsonValueKind.Object ? current : null;
    }

    private static bool IsSheetName(string name) =>
        name.Contains(SheetMarker, StringComparison.Ordinal)
        && (name.EndsWith(".webp", StringComparison.Ordinal) || name.EndsWith(".png", StringComparison.Ordinal));

    private static Entry? ToEntry(JsonProperty file, long dataStart, long archiveLength)
    {
        if (file.Value.ValueKind != JsonValueKind.Object
            || !file.Value.TryGetProperty("offset", out var offsetText)
            || offsetText.ValueKind != JsonValueKind.String
            || !long.TryParse(offsetText.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var offset)
            || !file.Value.TryGetProperty("size", out var size)
            || size.ValueKind != JsonValueKind.Number
            || !size.TryGetInt32(out var length)
            || length is < 1 or > CodexPetSource.MaximumBytes
            || offset > archiveLength
            || dataStart + length > archiveLength - offset)
        {
            return null;
        }

        return new Entry(file.Name, dataStart + offset, length);
    }

    private CodexPetSource? Select(string id)
    {
        using var stream = CodexPetFile.Open(_path);
        var entry = _sheets.FirstOrDefault(sheet =>
            sheet.Name.StartsWith(id + SheetMarker, StringComparison.Ordinal) && IsPetSheet(stream, sheet));
        return entry is null
            ? null
            : new CodexPetSource(
                CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id),
                Rows: null,
                _path,
                entry.Position,
                entry.Length,
                $"{_stamp}|{entry.Name}");
    }

    private static bool IsPetSheet(Stream stream, Entry entry)
    {
        Span<byte> header = stackalloc byte[SpriteImageSize.HeaderLength];
        stream.Seek(entry.Position, SeekOrigin.Begin);
        var count = stream.ReadAtLeast(header, Math.Min(header.Length, entry.Length), throwOnEndOfStream: false);
        return SpriteImageSize.Read(header[..count]) is { } size
            && CodexPetSheetRules.Rows(size.Width, size.Height, expected: null) is not null;
    }

    private sealed record Header(byte[] Json, long DataStart);

    private sealed record Entry(string Name, long Position, int Length);
}
