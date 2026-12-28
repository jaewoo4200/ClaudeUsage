using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>What the connection window and the Gemini status views need.</summary>
public interface IGeminiConnection
{
    /// <summary>Raised on the UI thread when anything below changed.</summary>
    event EventHandler? Changed;

    /// <summary>The approved automatic-reconnect source, only after it was verified.</summary>
    GeminiRecoverySource? RecoverySource { get; }

    /// <summary>One localized line about the last automatic reconnect, or null.</summary>
    string? RecoveryAttemptSummary { get; }

    /// <summary>One localized line about the last failed read, or null.</summary>
    string? RefreshFailureSummary { get; }

    /// <summary>Checks the session with one real request, then saves it and shows Gemini.</summary>
    /// <param name="cookieHeader">A Cookie header that holds only the needed names.</param>
    /// <param name="accountIndex">Google account number from 0 to 9.</param>
    /// <param name="recoverySource">Set only when the user approved automatic reconnection.</param>
    /// <param name="cancellationToken">Cancelled when the window closes.</param>
    /// <exception cref="GeminiUsageException">The session was rejected or could not be saved.</exception>
    Task ConnectAsync(
        string cookieHeader,
        int accountIndex,
        GeminiRecoverySource? recoverySource,
        CancellationToken cancellationToken = default);

    /// <summary>Takes back the approval. The saved session stays.</summary>
    void DisableRecovery();

    /// <returns>False when the saved session could not be deleted. Reading stops either way.</returns>
    bool Disconnect();
}
