using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views;

/// <summary>A connection step failed in a way the user can act on.</summary>
/// <param name="messageKey">Key in the shared string table.</param>
internal sealed class BrowserConnectionException(string messageKey, Exception? innerException = null)
    : Exception($"Browser connection failed: {messageKey}.", innerException)
{
    public string MessageKey { get; } = messageKey;
}

/// <summary>Turns failures into fixed texts, so no cookie, path or system message is shown.</summary>
internal static class BrowserConnectionMessages
{
    internal static LocalizedMessage For(Exception exception) => new(exception switch
    {
        BrowserSessionException browser => KeyOf(browser.Error),
        GeminiUsageException gemini => KeyOf(gemini.Error),
        BrowserConnectionException connection => connection.MessageKey,
        _ => "login_session_rejected",
    });

    private static string KeyOf(BrowserSessionError error) => error switch
    {
        BrowserSessionError.ConsentRequired => "browser_consent_required",
        BrowserSessionError.NoSession => "browser_no_session",
        BrowserSessionError.AccessDenied => "browser_access_denied",
        BrowserSessionError.Unreadable => "browser_read_failed",
        BrowserSessionError.Ambiguous => "browser_ambiguous",
        BrowserSessionError.BrowserUnavailable => "browser_unavailable",
        _ => "login_session_rejected",
    };

    private static string KeyOf(GeminiUsageError error) => error switch
    {
        GeminiUsageError.InvalidCookie => "gemini_invalid_cookie",
        GeminiUsageError.AuthExpired => "gemini_session_expired",
        GeminiUsageError.RequestRejected => "gemini_request_rejected",
        GeminiUsageError.ResponseChanged => "gemini_response_changed",
        GeminiUsageError.NoLimits => "gemini_no_limits",
        GeminiUsageError.RateLimited => "gemini_rate_limited",
        GeminiUsageError.Network => "gemini_network_error",
        GeminiUsageError.Keychain => "login_keychain_error",
        GeminiUsageError.KeychainRead => "gemini_keychain_read_error",
        GeminiUsageError.StoredSessionMissing => "gemini_stored_session_missing",
        GeminiUsageError.AutomaticReconnectNeedsAction => "gemini_reconnect_needs_action",
        _ => "login_session_rejected",
    };
}
