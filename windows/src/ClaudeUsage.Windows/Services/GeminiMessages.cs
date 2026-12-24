using System.Text.Json;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>Finds the text for everything the Gemini connection can report.</summary>
public static class GeminiMessages
{
    public const string RefreshInterruptedKey = "gemini_refresh_interrupted";
    public const string RemoveFailedKey = "gemini_keychain_remove_error";

    public static string KeyOf(GeminiUsageError error) => error switch
    {
        GeminiUsageError.InvalidCookie => "gemini_invalid_cookie",
        GeminiUsageError.AuthExpired => "gemini_session_expired",
        GeminiUsageError.RequestRejected => "gemini_request_rejected",
        GeminiUsageError.ResponseChanged => "gemini_response_changed",
        GeminiUsageError.NoLimits => "gemini_no_limits",
        GeminiUsageError.RateLimited => "gemini_rate_limited",
        GeminiUsageError.Network => "gemini_network_error",
        GeminiUsageError.Keychain => "login_keychain_error",
        GeminiUsageError.AutomaticReconnectNeedsAction => "gemini_reconnect_needs_action",
        GeminiUsageError.KeychainRead => "gemini_keychain_read_error",
        GeminiUsageError.StoredSessionMissing => "gemini_stored_session_missing",
        _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
    };

    public static string KeyOf(GeminiRecoveryOutcome outcome) =>
        "gemini_recovery_" + JsonNamingPolicy.CamelCase.ConvertName(outcome.ToString());

    public static string Summary(GeminiRecoveryAttempt attempt, AppLanguage language, TimeZoneInfo zone) =>
        L10n.Format(
            "gemini_recovery_attempt",
            language,
            ShortTime(attempt.StartedAt, language, zone),
            L10n.T(KeyOf(attempt.Outcome), language));

    public static string Summary(GeminiRefreshFailure failure, AppLanguage language, TimeZoneInfo zone) =>
        L10n.Format(
            "gemini_refresh_failure",
            language,
            ShortTime(failure.ObservedAt, language, zone),
            L10n.T(KeyOf(failure.Error), language));

    private static string ShortTime(DateTimeOffset time, AppLanguage language, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(time, zone).ToString(
            language == AppLanguage.Korean ? "M월 d일 tt h:mm" : "MMM d, h:mm tt",
            L10n.Culture(language));
}
