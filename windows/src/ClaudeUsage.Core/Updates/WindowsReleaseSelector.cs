namespace ClaudeUsage.Core.Updates;

/// <summary>A newer release that passed every check.</summary>
/// <param name="Version">The offered version.</param>
/// <param name="Tag">The full Git tag, for example <c>windows-v1.9.0</c>.</param>
/// <param name="ReleasePage">Built by the app, never taken from the network answer.</param>
public sealed record AvailableUpdate(ReleaseVersion Version, string Tag, Uri ReleasePage)
{
    /// <summary>The version as the UI shows it, for example <c>v1.9.0</c>.</summary>
    public string DisplayVersion => $"v{Version}";
}

/// <summary>
/// Picks the Windows release to offer. macOS and Windows share one repository: GitHub's
/// "latest release" is always the macOS one, so Windows releases are found by their tag.
/// </summary>
public static class WindowsReleaseSelector
{
    public const string TagPrefix = "windows-v";
    private const string ReleasePagePrefix = "https://github.com/jaewoo4200/ClaudeUsage/releases/tag/";

    /// <returns>The highest release that can be offered, or null when there is none.</returns>
    public static AvailableUpdate? FindUpdate(
        IEnumerable<PublishedRelease> releases,
        string installedVersion)
    {
        ArgumentNullException.ThrowIfNull(releases);
        if (!ReleaseVersion.TryParse(installedVersion, out var installed))
        {
            return null;
        }

        return releases
            .Select(Offer)
            .OfType<AvailableUpdate>()
            .Where(update => update.Version > installed)
            .MaxBy(update => update.Version);
    }

    /// <summary>The ZIP that <c>windows/scripts/package.ps1</c> builds for a version.</summary>
    public static string PortableAssetName(string version) => $"ClaudeUsage-Windows-{version}-win-x64.zip";

    private static AvailableUpdate? Offer(PublishedRelease release)
    {
        if (release.Draft
            || release.Prerelease
            || release.TagName is not { } tag
            || !tag.StartsWith(TagPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var versionText = tag[TagPrefix.Length..];
        if (versionText.StartsWith('v') || !ReleaseVersion.TryParse(versionText, out var version))
        {
            return null;
        }

        // Comparing the whole address leaves no room for another host, port, user or query.
        var releasePage = ReleasePagePrefix + tag;
        if (!string.Equals(release.HtmlUrl, releasePage, StringComparison.Ordinal))
        {
            return null;
        }

        // A release without the Windows download is not an update for this app.
        var assetName = PortableAssetName(versionText);
        var hasDownload = release.Assets?.Any(asset =>
            asset is { Size: > 0 } && string.Equals(asset.Name, assetName, StringComparison.Ordinal)) == true;
        return hasDownload ? new AvailableUpdate(version, tag, new Uri(releasePage)) : null;
    }
}
