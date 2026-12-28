using System.IO;
using System.Security;
using ClaudeUsage.Core.History;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Composition;

/// <summary>
/// Where the app keeps its files. Diagnostic modes get an empty folder of their own, which is
/// deleted at the end, so they can neither read nor change what the user saved.
/// </summary>
internal sealed class AppStorage : IDisposable
{
    private readonly string? _temporaryFolder;

    private AppStorage(string? temporaryFolder) => _temporaryFolder = temporaryFolder;

    public static AppStorage ForUser() => new(temporaryFolder: null);

    public static AppStorage Temporary() => new(Path.Combine(
        Path.GetTempPath(),
        "ClaudeUsage",
        $"diagnostic-{Environment.ProcessId}-{Guid.NewGuid():N}"));

    public IClaudeCookieStore ClaudeSession() => new DpapiClaudeCookieStore(PathOf("claude-session.dat"));

    public IGeminiSessionStore GeminiSession() => new GeminiSessionStore(PathOf(GeminiSessionStore.FileName));

    public IGeminiConnectionRecordStore GeminiRecords() =>
        new GeminiConnectionRecordStore(PathOf(GeminiConnectionRecordStore.FileName));

    public UsageHistoryStore History() => new(PathOf("usage-history.json"));

    public void Dispose()
    {
        if (_temporaryFolder is null || !Directory.Exists(_temporaryFolder))
        {
            return;
        }

        try
        {
            Directory.Delete(_temporaryFolder, recursive: true);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            // It holds invented data only, and leaving it must not fail the diagnostic run.
        }
    }

    /// <summary>Null selects the default place of each store.</summary>
    private string? PathOf(string fileName) =>
        _temporaryFolder is null ? null : Path.Combine(_temporaryFolder, fileName);
}
