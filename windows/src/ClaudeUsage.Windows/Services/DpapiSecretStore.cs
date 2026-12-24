using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// One secret kept in one file, encrypted for the current Windows account. Writes replace the
/// file atomically, and a failed read never deletes it.
/// </summary>
public sealed class DpapiSecretStore
{
    private const int MaximumSecretBytes = 128 * 1024;
    private const int MaximumProtectedBytes = 1024 * 1024;

    private readonly byte[] _optionalEntropy;
    private readonly Action<string> _validate;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    /// <param name="storagePath">Absolute or relative path of the encrypted file.</param>
    /// <param name="entropy">Purpose string mixed into the encryption, unique for each secret.</param>
    /// <param name="validate">Throws <see cref="ArgumentException"/> for a value that must not be used.</param>
    public DpapiSecretStore(string storagePath, string entropy, Action<string>? validate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storagePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(entropy);
        StoragePath = Path.GetFullPath(storagePath);
        _optionalEntropy = Encoding.UTF8.GetBytes(entropy);
        _validate = validate ?? RequireValue;
        CleanupTemporaryFilesBestEffort();
    }

    /// <summary>The folder that holds every per-user file of the app.</summary>
    public static string DefaultPath(string fileName) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ClaudeUsage",
        fileName);

    public string StoragePath { get; }

    public async Task<string?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken);
        try
        {
            return await LoadCoreAsync(cancellationToken);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    private async Task<string?> LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(StoragePath))
        {
            return null;
        }

        var fileInfo = new FileInfo(StoragePath);
        if (fileInfo.Length is <= 0 or > MaximumProtectedBytes)
        {
            throw new CryptographicException("The saved session has an invalid size.");
        }

        var protectedBytes = await File.ReadAllBytesAsync(StoragePath, cancellationToken);
        byte[]? plaintextBytes = null;
        try
        {
            plaintextBytes = ProtectedData.Unprotect(
                protectedBytes,
                _optionalEntropy,
                DataProtectionScope.CurrentUser);
            if (plaintextBytes.Length is <= 0 or > MaximumSecretBytes)
            {
                throw new CryptographicException("The saved session has an invalid payload.");
            }

            var secret = Encoding.UTF8.GetString(plaintextBytes);
            _validate(secret);
            return secret;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
            if (plaintextBytes is not null)
            {
                CryptographicOperations.ZeroMemory(plaintextBytes);
            }
        }
    }

    public async Task SaveAsync(
        string secret,
        CancellationToken cancellationToken = default)
    {
        _validate(secret);

        await _ioGate.WaitAsync(cancellationToken);
        try
        {
            await SaveCoreAsync(secret, cancellationToken);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    private async Task SaveCoreAsync(
        string secret,
        CancellationToken cancellationToken)
    {
        var plaintextBytes = Encoding.UTF8.GetBytes(secret);
        if (plaintextBytes.Length > MaximumSecretBytes)
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            throw new ArgumentException("The secret is too large.", nameof(secret));
        }

        byte[]? protectedBytes = null;
        string? temporaryPath = null;
        try
        {
            protectedBytes = ProtectedData.Protect(
                plaintextBytes,
                _optionalEntropy,
                DataProtectionScope.CurrentUser);

            var directory = Path.GetDirectoryName(StoragePath);
            if (string.IsNullOrEmpty(directory))
            {
                directory = Directory.GetCurrentDirectory();
            }

            Directory.CreateDirectory(directory);
            temporaryPath = Path.Combine(
                directory,
                $".{Path.GetFileName(StoragePath)}.{Guid.NewGuid():N}.tmp");

            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 16 * 1024,
                             FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(protectedBytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, StoragePath, overwrite: true);
            temporaryPath = null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            if (protectedBytes is not null)
            {
                CryptographicOperations.ZeroMemory(protectedBytes);
            }

            if (temporaryPath is not null)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (IOException)
                {
                    // Best effort after a cancelled or failed atomic write.
                }
                catch (UnauthorizedAccessException)
                {
                    // Best effort after a cancelled or failed atomic write.
                }
            }
        }
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken);
        try
        {
            ClearCore();
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task<bool> ClearIfMatchesAsync(
        string expectedSecret,
        CancellationToken cancellationToken = default)
    {
        _validate(expectedSecret);
        await _ioGate.WaitAsync(cancellationToken);
        try
        {
            var currentSecret = await LoadCoreAsync(cancellationToken);
            if (!string.Equals(
                    currentSecret,
                    expectedSecret,
                    StringComparison.Ordinal))
            {
                return false;
            }

            ClearCore();
            return true;
        }
        finally
        {
            _ioGate.Release();
        }
    }

    private void ClearCore()
    {
        try
        {
            File.Delete(StoragePath);
            DeleteTemporaryFilesStrict();
            if (File.Exists(StoragePath) || Directory.Exists(StoragePath))
            {
                throw new IOException("The session path remains after deletion.");
            }
        }
        catch (DirectoryNotFoundException)
        {
            // Already clear.
        }
        catch (Exception exception) when (exception is IOException
                                               or UnauthorizedAccessException
                                               or System.Security.SecurityException)
        {
            throw new IOException(
                "The saved session could not be deleted completely.",
                exception);
        }
    }

    private void CleanupTemporaryFilesBestEffort()
    {
        try
        {
            DeleteTemporaryFilesStrict();
        }
        catch (Exception exception) when (exception is IOException
                                               or UnauthorizedAccessException
                                               or System.Security.SecurityException)
        {
            // A later startup or explicit logout retries the bounded cleanup.
        }
    }

    private void DeleteTemporaryFilesStrict()
    {
        var directory = Path.GetDirectoryName(StoragePath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        var pattern = $".{Path.GetFileName(StoragePath)}.*.tmp";
        foreach (var temporaryPath in Directory.EnumerateFiles(
                     directory,
                     pattern,
                     SearchOption.TopDirectoryOnly))
        {
            File.Delete(temporaryPath);
        }

        if (Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly).Any())
        {
            throw new IOException("One or more temporary session files remain after deletion.");
        }
    }

    private static void RequireValue(string secret) =>
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
}
