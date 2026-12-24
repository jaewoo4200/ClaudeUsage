using System.IO;
using System.Security;
using System.Text;
using ClaudeUsage.Core.Gemini;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Keeps the readable connection records in their own file, so that resetting the app settings
/// cannot change what the user approved.
/// </summary>
/// <remarks>Used from the UI thread only.</remarks>
public sealed class GeminiConnectionRecordStore : IGeminiConnectionRecordStore
{
    public const string FileName = "gemini-connection.json";

    private readonly string _path;
    private readonly string _temporaryPath;
    private GeminiConnectionRecords? _records;

    public GeminiConnectionRecordStore(string? storagePath = null)
    {
        _path = Path.GetFullPath(storagePath ?? DpapiSecretStore.DefaultPath(FileName));
        _temporaryPath = _path + ".tmp";
    }

    /// <summary>A file that cannot be opened counts as empty for now and is tried again.</summary>
    public GeminiConnectionRecords Current
    {
        get
        {
            _records ??= TryRead();
            return _records ?? GeminiConnectionRecords.Empty;
        }
    }

    public bool Save(GeminiConnectionRecords records)
    {
        ArgumentNullException.ThrowIfNull(records);
        _records = records;
        if (records.IsEmpty)
        {
            return TryDelete();
        }

        // A full disk can refuse the new file. An approval that was taken back must still go.
        return TryWrite(records) || (records.Source is null && TryDelete());
    }

    private GeminiConnectionRecords? TryRead()
    {
        try
        {
            return File.Exists(_path)
                ? GeminiConnectionRecords.FromJson(File.ReadAllText(_path))
                : GeminiConnectionRecords.Empty;
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            return null;
        }
    }

    private bool TryWrite(GeminiConnectionRecords records)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using (var stream = new FileStream(
                       _temporaryPath,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None,
                       bufferSize: 4096,
                       FileOptions.WriteThrough))
            {
                stream.Write(Encoding.UTF8.GetBytes(records.ToJson()));
                stream.Flush(flushToDisk: true);
            }

            File.Move(_temporaryPath, _path, overwrite: true);
            return true;
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            TryDeleteTemporaryFile();
            return false;
        }
    }

    private bool TryDelete()
    {
        TryDeleteTemporaryFile();
        try
        {
            File.Delete(_path);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            return false;
        }
    }

    private void TryDeleteTemporaryFile()
    {
        try
        {
            File.Delete(_temporaryPath);
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            // The next write replaces it.
        }
    }

    private static bool IsFileFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException or NotSupportedException;
}
