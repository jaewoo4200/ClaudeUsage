using System.ComponentModel;
using System.Net;

namespace ClaudeUsage.Windows.Services;

public enum ClaudeUsageErrorKind
{
    /// <summary>There is no saved session, or it cannot be read or sent.</summary>
    NoCookie,

    /// <summary>claude.ai refused the session.</summary>
    AuthenticationExpired,

    /// <summary>
    /// claude.ai did not answer, or not with a success. The message is meant to be shown after
    /// the <c>network_error_prefix</c> text.
    /// </summary>
    Network,

    /// <summary>The answer has an unknown shape.</summary>
    InvalidResponse,
}

/// <summary>Messages never contain the session, an account id or a response body.</summary>
public sealed class ClaudeUsageException : Exception
{
    // System error codes. Windows describes them in its own language.
    private const int UnexpectedNetworkError = 59;
    private const int TimeoutExpired = 1460;

    public ClaudeUsageException(
        ClaudeUsageErrorKind kind,
        string message,
        Exception? innerException = null,
        HttpStatusCode? statusCode = null)
        : base(message, innerException)
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public ClaudeUsageErrorKind Kind { get; }

    public HttpStatusCode? StatusCode { get; }

    /// <summary>For an answer that is not a success.</summary>
    internal static ClaudeUsageException FromStatus(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? new(ClaudeUsageErrorKind.AuthenticationExpired, "The Claude session has expired.", null, statusCode)
            : new(ClaudeUsageErrorKind.Network, $"HTTP {(int)statusCode}", null, statusCode);

    /// <summary>For a request that failed on the way. Uses the reason Windows gives, if there is one.</summary>
    internal static ClaudeUsageException FromTransport(Exception exception) =>
        new(ClaudeUsageErrorKind.Network, SystemReason(exception) ?? SystemText(UnexpectedNetworkError), exception);

    internal static ClaudeUsageException TimedOut() =>
        new(ClaudeUsageErrorKind.Network, SystemText(TimeoutExpired));

    private static string? SystemReason(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            // Socket errors are among them. Their own message can end with the address they tried.
            if (current is Win32Exception system)
            {
                return SystemText(system.NativeErrorCode);
            }
        }

        return null;
    }

    private static string SystemText(int errorCode) => new Win32Exception(errorCode).Message;
}
