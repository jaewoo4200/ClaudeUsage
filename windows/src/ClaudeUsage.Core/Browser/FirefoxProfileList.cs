namespace ClaudeUsage.Core.Browser;

/// <param name="Name">The name Firefox uses for <c>-P</c>.</param>
/// <param name="Directory">Absolute local folder.</param>
public sealed record FirefoxProfile(string Name, string Directory);

/// <summary>
/// Reads the text of Firefox's <c>profiles.ini</c>. The profile an installation starts with comes
/// first, then the general default, then file order.
/// </summary>
public static class FirefoxProfileList
{
    private const string InstallSectionPrefix = "Install";
    private const string ProfileSectionPrefix = "Profile";

    public static IReadOnlyList<FirefoxProfile> Parse(string text, string rootDirectory)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        var sections = ReadSections(text);
        var installDefaults = sections
            .Where(section => section.Name.StartsWith(InstallSectionPrefix, StringComparison.Ordinal))
            .Select(section => ResolveDirectory(section.Value("Default"), isRelative: null, rootDirectory))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. sections
            .Where(section => section.Name.StartsWith(ProfileSectionPrefix, StringComparison.Ordinal))
            .Select(section => (
                Name: section.Value("Name"),
                Directory: ResolveDirectory(
                    section.Value("Path"),
                    section.Value("IsRelative") == "1",
                    rootDirectory),
                IsDefault: section.Value("Default") == "1"))
            .Where(profile => !string.IsNullOrWhiteSpace(profile.Name) && profile.Directory is not null)
            .OrderBy(profile => installDefaults.Contains(profile.Directory!) ? 0 : profile.IsDefault ? 1 : 2)
            .Select(profile => new FirefoxProfile(profile.Name!, profile.Directory!))
            .DistinctBy(profile => profile.Directory, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>True for a path on a drive letter. Network and device paths are refused.</summary>
    public static bool IsLocalAbsolutePath(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && path.Length >= 3
        && char.IsAsciiLetter(path[0])
        && path[1] == ':'
        && path[2] is '\\' or '/'
        && path.IndexOfAny(Path.GetInvalidPathChars()) < 0;

    private static string? ResolveDirectory(string? path, bool? isRelative, string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(path) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            return null;
        }

        // Installation sections do not say whether their path is relative.
        var full = isRelative ?? !Path.IsPathRooted(path) ? Path.Combine(rootDirectory, path) : path;
        return IsLocalAbsolutePath(full) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(full)) : null;
    }

    private static List<Section> ReadSections(string text)
    {
        var sections = new List<Section>();
        foreach (var line in text.Split('\n').Select(line => line.Trim()))
        {
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                sections.Add(new Section(line[1..^1], new Dictionary<string, string>(StringComparer.Ordinal)));
            }
            else if (line.IndexOf('=') is > 0 and var separator && sections.Count > 0)
            {
                sections[^1].Values.TryAdd(line[..separator].Trim(), line[(separator + 1)..].Trim());
            }
        }

        return sections;
    }

    private sealed record Section(string Name, Dictionary<string, string> Values)
    {
        public string? Value(string key) => Values.GetValueOrDefault(key);
    }
}
