using System.IO;

namespace ClaudeUsage.Windows.Tests;

/// <summary>A folder of its own for each test, removed afterwards.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("claudeusage-test-");

    public string FullName => _directory.FullName;

    public string PathOf(params string[] parts) => Path.Combine([_directory.FullName, .. parts]);

    public void Dispose()
    {
        if (Directory.Exists(FullName))
        {
            _directory.Delete(recursive: true);
        }
    }
}
