using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>Asks Google once with the given session.</summary>
public interface IGeminiUsageClient
{
    /// <exception cref="GeminiUsageException">Every failure except cancellation.</exception>
    Task<GeminiUsageFetch> FetchAsync(
        GeminiWebSession session,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The saved session. Calls finish before they return, so nothing can come between checking that
/// a connection is still wanted and saving it.
/// </summary>
public interface IGeminiSessionStore
{
    /// <returns>Null when nothing was saved.</returns>
    /// <exception cref="GeminiUsageException">
    /// <see cref="GeminiUsageError.KeychainRead"/>: something is saved but cannot be read.
    /// </exception>
    GeminiWebSession? Load();

    /// <param name="session">The session to keep instead of the saved one.</param>
    /// <param name="allowInteraction">False when no user is waiting, so nothing may ask.</param>
    /// <returns>False when the previous session is still the saved one.</returns>
    bool Save(GeminiWebSession session, bool allowInteraction);

    /// <returns>True when no session is left, also when there was none.</returns>
    bool Clear();
}

/// <summary>The readable records. The copy in memory counts, even when the disk refuses one.</summary>
public interface IGeminiConnectionRecordStore
{
    GeminiConnectionRecords Current { get; }

    /// <returns>False when the disk may still hold the previous records.</returns>
    bool Save(GeminiConnectionRecords records);
}

/// <summary>The parts <see cref="GeminiConnectionManager"/> works with.</summary>
public sealed record GeminiConnectionServices(
    IGeminiSessionStore Sessions,
    IGeminiConnectionRecordStore Records,
    IGeminiUsageClient Usage,
    IBrowserSessionImporter Importer);
