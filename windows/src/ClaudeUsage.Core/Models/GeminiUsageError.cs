namespace ClaudeUsage.Core.Models;

/// <summary>Why Gemini usage could not be read. Names are written to disk, so keep them.</summary>
public enum GeminiUsageError
{
    InvalidCookie,
    AuthExpired,
    RequestRejected,
    ResponseChanged,
    NoLimits,
    RateLimited,
    Network,
    Keychain,
    AutomaticReconnectNeedsAction,
    KeychainRead,
    StoredSessionMissing,
}

/// <summary>Never put a response body, cookie or account detail into the message.</summary>
public sealed class GeminiUsageException(GeminiUsageError error, Exception? innerException = null)
    : Exception($"Gemini usage failed: {error}.", innerException)
{
    public GeminiUsageError Error { get; } = error;

    /// <summary>The user has to sign in again before another request can work.</summary>
    public bool LoginRequired => Error is GeminiUsageError.AuthExpired
        or GeminiUsageError.AutomaticReconnectNeedsAction
        or GeminiUsageError.StoredSessionMissing;
}
