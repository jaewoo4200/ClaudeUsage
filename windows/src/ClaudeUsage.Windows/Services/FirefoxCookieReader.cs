using System.IO;
using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Reads one Firefox cookie file through a private copy, so the original is never locked or
/// changed. The copy is deleted after every read, whatever happened.
/// </summary>
/// <param name="copyRoot">A folder only this user can read.</param>
internal sealed class FirefoxCookieReader(string copyRoot)
{
    private const string CopyPrefix = "firefox-";
    private const string CopyName = "cookies.sqlite";
    private const string LogSuffix = "-wal";
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);

    // Firefox may write between the two copies. A second copy then holds a matching pair.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    internal static string DefaultCopyRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ClaudeUsage",
        "tmp");

    /// <exception cref="BrowserSessionException">The file is missing, refused or damaged.</exception>
    internal async Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(
        string databasePath,
        BrowserSessionScope scope,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ReadCopyAsync(databasePath, scope, cancellationToken).ConfigureAwait(false);
        }
        catch (FirefoxCookieDatabaseException)
        {
            await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return await ReadCopyAsync(databasePath, scope, cancellationToken).ConfigureAwait(false);
        }
        catch (FirefoxCookieDatabaseException exception)
        {
            throw new BrowserSessionException(BrowserSessionError.Unreadable, exception);
        }
    }

    /// <summary>Removes copies left by a crash. Call it once at startup, before the first read.</summary>
    internal async Task SweepAsync(CancellationToken cancellationToken = default)
    {
        foreach (var directory in FindCopies())
        {
            await BrowserFolderCleanup.DeleteAsync(directory, attempts: 2, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private string[] FindCopies()
    {
        try
        {
            return Directory.Exists(copyRoot) ? Directory.GetDirectories(copyRoot, CopyPrefix + "*") : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private async Task<IReadOnlyList<BrowserCookieRecord>> ReadCopyAsync(
        string databasePath,
        BrowserSessionScope scope,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(copyRoot, CopyPrefix + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            var copy = Path.Combine(directory, CopyName);
            await CopyLogAsync(databasePath + LogSuffix, copy + LogSuffix, cancellationToken)
                .ConfigureAwait(false);
            await CopyAsync(databasePath, copy, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return FirefoxCookieDatabase.Read(copy, scope);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new BrowserSessionException(ErrorOf(exception), exception);
        }
        finally
        {
            // The copy holds sessions, so a cancelled read deletes it too.
            await BrowserFolderCleanup.DeleteAsync(directory, cancellationToken: CancellationToken.None)
                .ConfigureAwait(false);
        }
    }

    private static BrowserSessionError ErrorOf(Exception exception) => exception switch
    {
        FileNotFoundException or DirectoryNotFoundException => BrowserSessionError.NoSession,
        UnauthorizedAccessException => BrowserSessionError.AccessDenied,
        { HResult: SharingViolation or LockViolation } => BrowserSessionError.AccessDenied,
        _ => BrowserSessionError.Unreadable,
    };

    private static async Task CopyLogAsync(string source, string target, CancellationToken cancellationToken)
    {
        try
        {
            await CopyAsync(source, target, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            // Firefox closed normally, so everything is in the main file.
        }
    }

    private static async Task CopyAsync(string source, string target, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(source, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
        });
        await using var output = new FileStream(target, new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            Options = FileOptions.Asynchronous,
        });
        await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
    }
}
