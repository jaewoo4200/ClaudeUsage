using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

public interface ICodexLocalCostService
{
    /// <returns>Null when Codex has no log folder.</returns>
    /// <exception cref="OperationCanceledException">The scan was cancelled.</exception>
    Task<TokenCostEstimate?> FetchAsync(
        DateTimeOffset? now = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Estimates today's Codex API cost from the session logs on this PC. Keep one instance: it
/// remembers the files that did not change between two scans.
/// </summary>
public sealed class CodexLocalCostService : ICodexLocalCostService
{
    private readonly LocalUsageFileCache<CodexLogFile> _cache = new();
    private readonly string _codexHome;
    private readonly TimeProvider _time;

    public CodexLocalCostService(string? codexHome = null, TimeProvider? time = null)
    {
        _codexHome = codexHome ?? LocalUsagePaths.CodexHome();
        _time = time ?? TimeProvider.System;
    }

    public string CodexHome => _codexHome;

    public Task<TokenCostEstimate?> FetchAsync(
        DateTimeOffset? now = null,
        CancellationToken cancellationToken = default) =>
        CodexLocalCostScanner.ScanAsync(
            _codexHome,
            now ?? _time.GetLocalNow(),
            _time.LocalTimeZone,
            cancellationToken,
            _cache);
}
