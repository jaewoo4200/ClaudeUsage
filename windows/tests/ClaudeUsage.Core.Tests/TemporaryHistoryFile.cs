using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Tests;

/// <summary>A history file in its own temporary folder, removed when the test ends.</summary>
internal sealed class TemporaryHistoryFile : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("ClaudeUsage-history-");

    public string FilePath => Path.Combine(_directory.FullName, "usage-history.json");

    /// <summary>Keeps every sample, however old and however close to the previous one.</summary>
    public UsageHistoryStore CreateStore() => new(
        FilePath,
        new UsageHistoryOptions
        {
            MinimumSampleInterval = TimeSpan.Zero,
            RetentionInterval = TimeSpan.FromDays(365 * 100),
        });

    public void Dispose() => _directory.Delete(recursive: true);
}
