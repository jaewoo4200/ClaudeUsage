using System.IO;
using System.Text;
using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>Lists Firefox profiles that have a cookie file. It never opens that file.</summary>
/// <param name="roots">Folders that hold a <c>profiles.ini</c>.</param>
internal sealed class FirefoxProfileCatalog(IReadOnlyList<string> roots)
{
    internal const string CookieFileName = "cookies.sqlite";

    private const string ProfileListName = "profiles.ini";
    private const string StorePackage = "Mozilla.Firefox_n80bbvh6b1yt2";
    private const int MaximumListBytes = 1024 * 1024;

    /// <summary>The classic installation and the Microsoft Store package.</summary>
    internal static IReadOnlyList<string> DefaultRoots { get; } =
    [
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Mozilla",
            "Firefox"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages",
            StorePackage,
            "LocalCache",
            "Roaming",
            "Mozilla",
            "Firefox"),
    ];

    internal IReadOnlyList<BrowserSessionStore> Discover() =>
        [.. FindProfiles().Select(profile => new BrowserSessionStore(
            BrowserNames.Firefox,
            profile.Directory,
            BrowserNames.FirefoxStoreKind,
            $"Firefox {profile.Name}",
            Path.Combine(profile.Directory, CookieFileName)))];

    /// <summary>The name Firefox knows the profile by, or null when it is no longer listed.</summary>
    internal string? FindName(string profileDirectory) =>
        FindProfiles().FirstOrDefault(profile =>
            string.Equals(profile.Directory, profileDirectory, StringComparison.OrdinalIgnoreCase))?.Name;

    private IEnumerable<FirefoxProfile> FindProfiles() =>
        roots
            .SelectMany(ReadList)
            .DistinctBy(profile => profile.Directory, StringComparer.OrdinalIgnoreCase)
            .Where(profile => File.Exists(Path.Combine(profile.Directory, CookieFileName)));

    private static IReadOnlyList<FirefoxProfile> ReadList(string root)
    {
        var path = Path.Combine(root, ProfileListName);
        try
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length <= MaximumListBytes
                ? FirefoxProfileList.Parse(File.ReadAllText(path, Encoding.UTF8), root)
                : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An unreadable list looks like a browser without profiles. The form says so.
            return [];
        }
    }
}
