using System.Diagnostics;
using System.IO;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Finds the Codex executables on this PC, best first. Nothing is remembered between calls, so an
/// installed, moved or removed Codex is noticed at once. A copy that belongs to the desktop app
/// comes before a separate installation, as on macOS.
/// </summary>
public sealed class CodexExecutableLocator
{
    private const string ExecutableName = "codex.exe";

    /// <summary>
    /// The command-line tool has hundreds of megabytes. A tiny file with its name inside a desktop
    /// installation starts the desktop app instead.
    /// </summary>
    private const long MinimumDesktopBytes = 1024 * 1024;

    private const int DesktopSearchDepth = 4;

    private readonly AppSettings _settings;
    private readonly Func<CodexSearchLocations> _locations;

    public CodexExecutableLocator(AppSettings settings)
        : this(settings, CodexSearchLocations.Current)
    {
    }

    internal CodexExecutableLocator(AppSettings settings, Func<CodexSearchLocations> locations)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _locations = locations ?? throw new ArgumentNullException(nameof(locations));
    }

    /// <summary>Looks at a few files and asks for the Store package only as a last resort.</summary>
    public bool HasCandidate
    {
        get
        {
            var locations = _locations();
            return ChosenByUser(locations) is not null
                || Installed(locations).Any()
                || Packaged(locations).Any();
        }
    }

    /// <summary>The best executable, or null when there is none.</summary>
    public string? Resolve() => Search().FirstOrDefault();

    /// <summary>
    /// Every usable executable in the order to try them. An executable chosen in the settings is
    /// the only one, so that choice is never silently replaced.
    /// </summary>
    public IReadOnlyList<string> FindCandidates() =>
        [.. Search().Distinct(StringComparer.OrdinalIgnoreCase)];

    private IEnumerable<string> Search()
    {
        var locations = _locations();
        return ChosenByUser(locations) is { } chosen
            ? [chosen]
            : Packaged(locations).Concat(Installed(locations));
    }

    private string? ChosenByUser(CodexSearchLocations locations) =>
        UsableOutsidePackages(_settings.CodexExecutablePath, locations);

    private static IEnumerable<string> Packaged(CodexSearchLocations locations)
    {
        if (locations.PackagePath() is { } package
            && Usable(Path.Combine(package, "app", "resources", ExecutableName), MinimumDesktopBytes) is { } path)
        {
            yield return path;
        }
    }

    private static IEnumerable<string> Installed(CodexSearchLocations locations)
    {
        var desktopFolders = new[]
        {
            Path.Combine(locations.LocalAppData, "OpenAI", "Codex", "bin"),
            Path.Combine(locations.LocalAppData, "Programs", "OpenAI", "Codex"),
        };
        foreach (var path in desktopFolders.SelectMany(NewestFirst))
        {
            yield return path;
        }

        string[] folders =
        [
            Path.Combine(locations.UserProfile, ".local", "bin"),
            .. SearchPathFolders(locations.SearchPath),
            NpmFolder(locations),
        ];
        foreach (var folder in folders)
        {
            if (UsableOutsidePackages(Path.Combine(folder, ExecutableName), locations) is { } path)
            {
                yield return path;
            }
        }
    }

    private static string[] NewestFirst(string root)
    {
        if (!Directory.Exists(root))
        {
            return [];
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = DesktopSearchDepth,
            IgnoreInaccessible = true,
        };
        try
        {
            return [.. new DirectoryInfo(root)
                .EnumerateFiles(ExecutableName, options)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Select(file => Usable(file.FullName, MinimumDesktopBytes))
                .OfType<string>()];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Codex folder search failed: {exception.GetType().Name}");
            return [];
        }
    }

    private static IEnumerable<string> SearchPathFolders(string? searchPath) =>
        (searchPath ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => folder.Trim().Trim('"'))
            .Where(folder => folder.Length > 0);

    /// <summary>The npm package keeps its native executable below the <c>codex.cmd</c> shim.</summary>
    private static string NpmFolder(CodexSearchLocations locations)
    {
        var (package, target) = locations.IsArm64
            ? ("codex-win32-arm64", "aarch64-pc-windows-msvc")
            : ("codex-win32-x64", "x86_64-pc-windows-msvc");
        return Path.Combine(
            locations.RoamingAppData,
            Path.Combine("npm", "node_modules", "@openai", "codex"),
            Path.Combine("node_modules", "@openai", package),
            Path.Combine("vendor", target, "bin"));
    }

    /// <summary>
    /// Packaged programs are only started through the package lookup, never from a stored path:
    /// that path is gone after the next update.
    /// </summary>
    private static string? UsableOutsidePackages(string? path, CodexSearchLocations locations) =>
        Usable(path, minimumBytes: 1) is { } usable
        && !usable.StartsWith(
            Path.Combine(locations.ProgramFiles, "WindowsApps") + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase)
            ? usable
            : null;

    private static string? Usable(string? path, long minimumBytes)
    {
        // A relative entry, for example "." on PATH, would run whatever lies in the current folder.
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return null;
        }

        try
        {
            var file = new FileInfo(Path.GetFullPath(path));
            return file.Exists
                && string.Equals(file.Name, ExecutableName, StringComparison.OrdinalIgnoreCase)
                && LengthBehindLink(file) >= minimumBytes
                && !StartsDesktopApp(file)
                    ? file.FullName
                    : null;
        }
        catch (Exception exception) when (
            exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Debug.WriteLine($"Codex executable validation failed: {exception.GetType().Name}");
            return null;
        }
    }

    /// <summary>A link itself has no length; package managers put links on PATH.</summary>
    private static long LengthBehindLink(FileInfo file) =>
        file.LinkTarget is not null && file.ResolveLinkTarget(returnFinalTarget: true) is FileInfo target
            ? target.Exists ? target.Length : 0
            : file.Length;

    /// <summary>
    /// The desktop app is called <c>Codex.exe</c> too. Starting it would open its window at every
    /// refresh. Its own files lie in a <c>resources</c> folder next to it.
    /// </summary>
    private static bool StartsDesktopApp(FileInfo file)
    {
        var resources = Path.Combine(file.DirectoryName ?? string.Empty, "resources");
        return File.Exists(Path.Combine(resources, "app.asar"))
            || File.Exists(Path.Combine(resources, ExecutableName));
    }
}
