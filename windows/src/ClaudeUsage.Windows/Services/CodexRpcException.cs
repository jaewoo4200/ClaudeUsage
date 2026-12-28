namespace ClaudeUsage.Windows.Services;

public enum CodexRpcErrorKind
{
    /// <summary>No Codex executable was found, or none could be started.</summary>
    Unavailable,

    /// <summary>Codex is signed out or its session expired.</summary>
    AuthenticationRequired,

    /// <summary>Codex did not send the usage limits in time.</summary>
    Timeout,

    /// <summary>The answer does not have the expected shape.</summary>
    Protocol,

    /// <summary>Codex ended before it sent the usage limits.</summary>
    ProcessExited,

    /// <summary>Codex refused the request; the message is its own explanation.</summary>
    Rejected,
}

/// <remarks>
/// Messages are shown after the localized "network error" prefix, in English as on macOS.
/// </remarks>
public sealed class CodexRpcException(CodexRpcErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public CodexRpcErrorKind Kind { get; } = kind;
}
