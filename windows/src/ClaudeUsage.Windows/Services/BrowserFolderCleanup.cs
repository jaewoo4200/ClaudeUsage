using System.IO;

namespace ClaudeUsage.Windows.Services;

/// <summary>Deletes folders that hold cookies, and waits for a browser process to let go of them.</summary>
internal static class BrowserFolderCleanup
{
    private static readonly TimeSpan RetryStep = TimeSpan.FromMilliseconds(150);

    /// <returns>False when the folder is still there after the last attempt.</returns>
    internal static async Task<bool> DeleteAsync(
        string path,
        int attempts = 5,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryDelete(path))
            {
                return true;
            }

            if (attempt >= attempts)
            {
                return false;
            }

            await Task.Delay(RetryStep * attempt, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }

            return true;
        }
        catch (DirectoryNotFoundException)
        {
            // Another clean-up already removed it.
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
