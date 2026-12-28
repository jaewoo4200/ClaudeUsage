using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json;

namespace ClaudeUsage.Core.Tests.CodexPet;

/// <summary>A temporary Codex settings folder with invented pets.</summary>
internal sealed class CodexPetFixtures : IDisposable
{
    private readonly List<string> _junctions = [];

    public CodexPetFixtures() => Directory.CreateDirectory(Home);

    public string Home { get; } = Path.Combine(Path.GetTempPath(), $"ClaudeUsage-pet-{Guid.NewGuid():N}");

    public string Pets => Path.Combine(Home, "pets");

    public void Dispose()
    {
        // Removes the links themselves first, so nothing is deleted through them.
        _junctions.ForEach(Directory.Delete);
        Directory.Delete(Home, recursive: true);
    }

    public void WriteConfig(string selected) =>
        File.WriteAllText(Path.Combine(Home, "config.toml"), $"[desktop]\nselected-avatar-id = '{selected}'\n");

    public void WriteState(object state) =>
        File.WriteAllBytes(
            Path.Combine(Home, ".codex-global-state.json"),
            JsonSerializer.SerializeToUtf8Bytes(state));

    public string WritePet(
        string id,
        object? version = null,
        string sheetPath = "spritesheet.png",
        byte[]? sheet = null,
        string folder = "pets",
        string manifest = "pet.json",
        string displayName = "Fixture Pet")
    {
        var directory = Path.Combine(Home, folder, id);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(
            Path.Combine(directory, manifest),
            JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
            {
                ["displayName"] = displayName,
                ["spriteVersionNumber"] = version ?? 1,
                ["spritesheetPath"] = sheetPath,
            }));
        if (sheet is not null)
        {
            var path = Path.Combine(directory, sheetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, sheet);
        }

        return directory;
    }

    /// <summary>Writes an archive with the layout of the desktop app and returns its path.</summary>
    public string WriteArchive(string name, params (string Name, byte[] Bytes)[] assets)
    {
        var offset = 0;
        var entries = new Dictionary<string, object>();
        foreach (var (assetName, bytes) in assets)
        {
            entries[assetName] = new { offset = offset.ToString(), size = bytes.Length };
            offset += bytes.Length;
        }

        return WriteArchive(name, entries, assets.SelectMany(asset => asset.Bytes).ToArray());
    }

    public string WriteArchive(string name, Dictionary<string, object> entries, byte[] data) =>
        WriteRawArchive(name, new { files = Folder("webview", Folder("assets", entries)) }, data);

    public string WriteRawArchive(string name, object header, byte[] data)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(header);
        var prefix = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(prefix, 4);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix.AsSpan(4), (uint)json.Length + 8);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix.AsSpan(8), (uint)json.Length + 4);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix.AsSpan(12), (uint)json.Length);
        var path = Path.Combine(Home, name);
        File.WriteAllBytes(path, [.. prefix, .. json, .. data]);
        return path;
    }

    /// <summary>The first bytes of a PNG. Enough for everything that does not decode it.</summary>
    public static byte[] Png(int width, int height)
    {
        var bytes = new byte[64];
        ((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13]).CopyTo(bytes);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        return bytes;
    }

    /// <summary>A sheet of 12 x 13 cells.</summary>
    public static byte[] Sheet(int rows) => Png(96, rows * 13);

    /// <summary>Junctions need no special rights, unlike symbolic links.</summary>
    public void CreateJunction(string path, string target)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            ArgumentList = { "/d", "/c", "mklink", "/J", path, target },
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        _junctions.Add(path);
    }

    private static Dictionary<string, object> Folder(string name, object files) =>
        new() { [name] = new { files } };
}
