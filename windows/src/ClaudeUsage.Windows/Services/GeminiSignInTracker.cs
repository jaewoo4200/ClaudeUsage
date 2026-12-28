using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

internal enum GeminiSignInState
{
    SignedOut,

    /// <summary>The session was there before the window opened. The user may want another account.</summary>
    AlreadySignedIn,

    /// <summary>A session appeared or changed while the window was open.</summary>
    JustSignedIn,
}

/// <summary>Tells a new sign-in from a session the profile already had.</summary>
/// <remarks>
/// Google replaces short-lived cookies on every page, so only the long-lived ones are compared.
/// </remarks>
internal sealed class GeminiSignInTracker(IEnumerable<BrowserCookieRecord> initial, TimeProvider time)
{
    private static readonly string[] SessionNames = ["SID", "__Secure-1PSID", "__Secure-3PSID"];

    private readonly string _initialSession = SessionOf(initial);

    internal GeminiSignInState Observe(IReadOnlyList<BrowserCookieRecord> cookies)
    {
        try
        {
            BrowserCookieHeader.Build(cookies, BrowserSessionProvider.Gemini, time.GetUtcNow());
        }
        catch (BrowserSessionException)
        {
            return GeminiSignInState.SignedOut;
        }

        return SessionOf(cookies) == _initialSession
            ? GeminiSignInState.AlreadySignedIn
            : GeminiSignInState.JustSignedIn;
    }

    private static string SessionOf(IEnumerable<BrowserCookieRecord> cookies) =>
        string.Join('\n', cookies
            .Where(cookie => SessionNames.Contains(cookie.Name, StringComparer.Ordinal))
            .Select(cookie => $"{cookie.Name}={cookie.Value}")
            .Order(StringComparer.Ordinal));
}
