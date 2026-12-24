using System.Text;

namespace ClaudeUsage.Core.Tests;

/// <summary>A folder with invented log files that disappears after the test.</summary>
internal sealed class TemporaryLogFolder : IDisposable
{
    public TemporaryLogFolder()
    {
        Root = Path.Combine(Path.GetTempPath(), $"ClaudeUsage-logs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string PathOf(string relativePath) => Path.Combine(Root, relativePath);

    public string Write(string relativePath, IEnumerable<string> lines) =>
        Write(relativePath, Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))));

    public string Write(string relativePath, byte[] content)
    {
        var path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A virus scanner can hold a file for a moment. The system cleans its temp folder.
        }
    }
}
