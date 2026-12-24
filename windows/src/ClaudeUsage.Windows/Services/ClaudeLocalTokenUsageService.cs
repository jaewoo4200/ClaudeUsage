using ClaudeUsage.Core.History;

namespace ClaudeUsage.Windows.Services;

public interface IClaudeLocalTokenUsageService
{
    /// <returns>Null when Claude Code has no log folder.</returns>
    /// <exception cref="OperationCanceledException">The scan was cancelled.</exception>
    Task<ClaudeLocalTokenUsage?> FetchAsync(
        DateTimeOffset? now = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Counts today's Claude Code tokens and their API cost in one pass. Keep one instance: it
/// remembers the files that did not change between two scans.
/// </summary>
public sealed class ClaudeLocalTokenUsageService : IClaudeLocalTokenUsageService
{
    private readonly LocalUsageFileCache<ClaudeLogFile> _cache = new();
    private readonly string _rootDirectory;
    private readonly TimeProvider _time;

    public ClaudeLocalTokenUsageService(
        string? rootDirectory = null,
        TimeProvider? time = null)
    {
        _rootDirectory = rootDirectory ?? LocalUsagePaths.ClaudeProjects();
        _time = time ?? TimeProvider.System;
    }

    public string RootDirectory => _rootDirectory;

    public Task<ClaudeLocalTokenUsage?> FetchAsync(
        DateTimeOffset? now = null,
        CancellationToken cancellationToken = default) =>
        ClaudeLocalTokenAggregator.ScanAsync(
            _rootDirectory,
            now ?? _time.GetLocalNow(),
            _time.LocalTimeZone,
            cancellationToken,
            _cache);
}
