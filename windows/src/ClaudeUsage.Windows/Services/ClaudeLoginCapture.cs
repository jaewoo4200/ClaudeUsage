using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ClaudeUsage.Windows.Services;

internal enum ClaudeLoginCaptureResult
{
    /// <summary>There is no session yet, or taking one is paused.</summary>
    Nothing,
    Saved,
    SaveFailed,
}

/// <summary>
/// Takes the session out of the sign-in window and saves it once. Taking it can be paused, and
/// pausing waits for a save that already started.
/// </summary>
internal sealed class ClaudeLoginCapture(IClaudeCookieStore cookieStore) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _isPaused = true;

    internal bool IsCompleted { get; private set; }

    private bool CanTake => !_isPaused && !IsCompleted;

    /// <summary>Allows taking a session. After a save this has no effect.</summary>
    internal void Resume() => _isPaused = false;

    /// <summary>Stops taking a session. Await <see cref="DrainAsync"/> for one that is being saved.</summary>
    internal void Pause() => _isPaused = true;

    internal async Task DrainAsync()
    {
        await _gate.WaitAsync();
        _gate.Release();
    }

    /// <summary>Saves the window's session when the page allows it.</summary>
    /// <param name="currentPage">The address of the main page.</param>
    /// <param name="readCookies">Called only when a session may be taken now.</param>
    /// <param name="cancellationToken">Cancelled when the window closes.</param>
    internal async Task<ClaudeLoginCaptureResult> TryTakeAsync(
        string? currentPage,
        Func<Task<IReadOnlyList<ClaudeLoginCookieCandidate>>> readCookies,
        CancellationToken cancellationToken)
    {
        if (!CanTake || !ClaudeLoginSecurityPolicy.CanCapture(currentPage))
        {
            return ClaudeLoginCaptureResult.Nothing;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!CanTake
                || ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(await readCookies()) is not { } header
                || !CanTake)
            {
                return ClaudeLoginCaptureResult.Nothing;
            }

            await cookieStore.SaveAsync(header, cancellationToken);
            IsCompleted = true;
            return ClaudeLoginCaptureResult.Saved;
        }
        catch (Exception exception) when (IsStorageOrBrowserFailure(exception))
        {
            return ClaudeLoginCaptureResult.SaveFailed;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Saves a session from the connection sheet, which was already checked.</summary>
    /// <returns>False when it could not be stored.</returns>
    internal async Task<bool> SaveAsync(string cookieHeader, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await cookieStore.SaveAsync(cookieHeader, cancellationToken);
            IsCompleted = true;
            return true;
        }
        catch (Exception exception) when (IsStorageOrBrowserFailure(exception))
        {
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private static bool IsStorageOrBrowserFailure(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or CryptographicException
            or InvalidOperationException
            or COMException
            or ArgumentException;
}
