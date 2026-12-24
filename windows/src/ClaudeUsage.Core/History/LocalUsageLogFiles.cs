using System.IO.Enumeration;

namespace ClaudeUsage.Core.History;

/// <param name="Paths">Full paths of the matching log files.</param>
/// <param name="IsComplete">False when a folder disappeared or broke off while it was listed.</param>
public sealed record LocalUsageLogListing(IReadOnlyList<string> Paths, bool IsComplete);

/// <summary>Finds the JSON line logs that may hold records of the current day.</summary>
public static class LocalUsageLogFiles
{
    private const string Extension = ".jsonl";

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        ReturnSpecialDirectories = false,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    /// <summary>
    /// Regular files below <paramref name="root"/> written at or after <paramref name="start"/>.
    /// Links and hidden files or folders are left out; the root itself may start with a dot.
    /// </summary>
    public static LocalUsageLogListing ModifiedSince(
        string root,
        DateTimeOffset start,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);
        var paths = new List<string>();
        try
        {
            foreach (var path in LogFiles(root))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (WasWrittenSince(path, start))
                {
                    paths.Add(path);
                }
            }

            return new LocalUsageLogListing(paths, IsComplete: true);
        }
        catch (Exception exception) when (LocalUsageLogReader.IsFileSystemError(exception))
        {
            return new LocalUsageLogListing(paths, IsComplete: false);
        }
    }

    private static FileSystemEnumerable<string> LogFiles(string root) =>
        new(root, static (ref FileSystemEntry entry) => entry.ToFullPath(), Options)
        {
            ShouldRecursePredicate = static (ref FileSystemEntry entry) => !HasHiddenName(ref entry),
            ShouldIncludePredicate = static (ref FileSystemEntry entry) =>
                !entry.IsDirectory
                && !HasHiddenName(ref entry)
                && Path.GetExtension(entry.FileName).Equals(Extension, StringComparison.OrdinalIgnoreCase),
        };

    private static bool HasHiddenName(ref FileSystemEntry entry) => entry.FileName.StartsWith('.');

    // Asked per file, because a directory listing can lag behind while a tool keeps its log open.
    private static bool WasWrittenSince(string path, DateTimeOffset start)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path) >= start.UtcDateTime;
        }
        catch (Exception exception) when (LocalUsageLogReader.IsFileSystemError(exception))
        {
            return false;
        }
    }
}
