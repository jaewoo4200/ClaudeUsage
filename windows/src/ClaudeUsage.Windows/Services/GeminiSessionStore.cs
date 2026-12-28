using System.IO;
using System.Security;
using System.Security.Cryptography;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>The Gemini session, encrypted for the current Windows account.</summary>
public sealed class GeminiSessionStore : IGeminiSessionStore
{
    public const string FileName = "gemini-session.dat";

    private const string Entropy = "ClaudeUsage.Windows/gemini.web-session/v1";

    private readonly DpapiSecretStore _store;

    public GeminiSessionStore(string? storagePath = null) =>
        _store = new DpapiSecretStore(storagePath ?? DpapiSecretStore.DefaultPath(FileName), Entropy);

    public string StoragePath => _store.StoragePath;

    public GeminiWebSession? Load()
    {
        try
        {
            return Wait(() => _store.LoadAsync()) is { } json ? GeminiWebSession.FromJson(json) : null;
        }
        catch (Exception exception)
        {
            // Whatever is wrong with it, the file stays: a later read may work.
            throw new GeminiUsageException(GeminiUsageError.KeychainRead, exception);
        }
    }

    /// <summary>Windows never asks here, so <paramref name="allowInteraction"/> changes nothing.</summary>
    public bool Save(GeminiWebSession session, bool allowInteraction)
    {
        ArgumentNullException.ThrowIfNull(session);
        return Succeeds(() => _store.SaveAsync(session.ToJson()));
    }

    public bool Clear() => Succeeds(() => _store.ClearAsync());

    private static bool Succeeds(Func<Task> change)
    {
        try
        {
            Wait(async () =>
            {
                await change();
                return true;
            });
            return true;
        }
        catch (Exception exception) when (exception is IOException
                                               or UnauthorizedAccessException
                                               or SecurityException
                                               or CryptographicException
                                               or ArgumentException
                                               or NotSupportedException)
        {
            return false;
        }
    }

    // Started on the thread pool, so blocking the UI thread for this small file cannot deadlock.
    private static T Wait<T>(Func<Task<T>> work) => Task.Run(work).GetAwaiter().GetResult();
}
