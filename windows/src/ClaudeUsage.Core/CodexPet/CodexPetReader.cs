namespace ClaudeUsage.Core.CodexPet;

/// <summary>
/// Finds the pet that is selected in the Codex app, ported from the macOS <c>CodexPetReader</c>.
/// It only reads the selection and the image; it never writes to Codex files or runs Codex.
/// </summary>
/// <remarks>Keeps the archive file lists it already read. Do not call it from two threads at once.</remarks>
public sealed class CodexPetReader
{
    private const string DefaultId = "codex";
    private const string UploadedPrefix = "uploaded:";
    private const string CloudPrefix = "pet_";

    private static readonly HashSet<string> BuiltInIds = new(StringComparer.Ordinal)
    {
        "codex", "bsod", "dewey", "fireball", "hoots", "null-signal", "rocky", "seedy", "stacky",
    };

    private readonly string _home;
    private readonly Func<IReadOnlyList<string>> _archives;
    private Dictionary<string, CodexPetArchive> _opened = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="home">The Codex settings folder, see <see cref="DefaultHome"/>.</param>
    /// <param name="archives">Paths of the ASAR archives to search, in order. Asked on every search.</param>
    public CodexPetReader(string home, Func<IReadOnlyList<string>> archives)
    {
        ArgumentException.ThrowIfNullOrEmpty(home);
        _home = home;
        _archives = archives ?? throw new ArgumentNullException(nameof(archives));
    }

    /// <summary><c>CODEX_HOME</c> when set, else <c>.codex</c> in the user profile.</summary>
    public static string DefaultHome() =>
        Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } home
            ? home
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");

    /// <summary>The selected pet, or null when it cannot be found. Another pet is never substituted.</summary>
    public CodexPetSource? Find()
    {
        var id = CodexPetSelection.SelectedId(_home) ?? DefaultId;
        if (id.StartsWith(UploadedPrefix + CloudPrefix, StringComparison.Ordinal))
        {
            id = id[UploadedPrefix.Length..];
        }

        if (id.StartsWith(CloudPrefix, StringComparison.Ordinal))
        {
            if (CodexPetSelection.LocalId(id, _home) is not { } localId)
            {
                return null;
            }

            id = localId;
        }

        if (id.StartsWith(CodexPetSelection.CustomPrefix, StringComparison.Ordinal))
        {
            return FindCustom(id[CodexPetSelection.CustomPrefix.Length..]);
        }

        return BuiltInIds.Contains(id) ? FindBuiltIn(id) : null;
    }

    private CodexPetSource? FindCustom(string name) =>
        CodexPetFolder.Find(Path.Combine(_home, "pets"), name, "pet.json")
        ?? CodexPetFolder.Find(Path.Combine(_home, "avatars"), name, "avatar.json");

    private CodexPetSource? FindBuiltIn(string id)
    {
        var opened = new Dictionary<string, CodexPetArchive>(StringComparer.OrdinalIgnoreCase);
        CodexPetSource? source = null;
        foreach (var path in _archives())
        {
            if (CodexPetArchive.Open(path, _opened.GetValueOrDefault(path)) is not { } archive)
            {
                continue;
            }

            opened[path] = archive;
            source = archive.Find(id);
            if (source is not null)
            {
                break;
            }
        }

        _opened = opened;
        return source;
    }
}
