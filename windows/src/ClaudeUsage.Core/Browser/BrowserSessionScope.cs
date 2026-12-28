namespace ClaudeUsage.Core.Browser;

/// <summary>Browser and store names. They are written to disk, so keep them.</summary>
public static class BrowserNames
{
    /// <summary>The app's own sign-in window.</summary>
    public const string App = "claudeusage";
    public const string AppStoreKind = "webview2";
    public const string AppProfile = "gemini";

    public const string Firefox = "firefox";
    public const string FirefoxStoreKind = "firefox";
}

/// <summary>The browsers, sites and cookies one service may use. Nothing else is ever read.</summary>
public sealed record BrowserSessionScope
{
    public const int MaximumAccountIndex = 9;

    private static readonly BrowserSessionScope Claude = new()
    {
        BrowserIds = [BrowserNames.Firefox],
        CookieDomains = ["claude.ai"],
        CookieNames = new HashSet<string>(["sessionKey", "lastActiveOrg"], StringComparer.Ordinal),
        RequestUri = new Uri("https://claude.ai/api/organizations"),
    };

    private static readonly BrowserSessionScope Gemini = new()
    {
        BrowserIds = [BrowserNames.App, BrowserNames.Firefox],
        CookieDomains = ["google.com", "gemini.google.com"],
        CookieNames = new HashSet<string>(
        [
            "SID", "HSID", "SSID", "APISID", "SAPISID", "SIDCC",
            "__Secure-1PSID", "__Secure-3PSID", "__Secure-1PAPISID", "__Secure-3PAPISID",
            "__Secure-1PSIDTS", "__Secure-3PSIDTS", "__Secure-1PSIDCC", "__Secure-3PSIDCC",
        ], StringComparer.Ordinal),
        RequestUri = new Uri(
            "https://gemini.google.com/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery"),
    };

    private BrowserSessionScope()
    {
    }

    /// <summary>Browsers the user can pick, the default first.</summary>
    public required IReadOnlyList<string> BrowserIds { get; init; }

    /// <summary>Exact cookie domains. Other subdomains are not included.</summary>
    public required IReadOnlyList<string> CookieDomains { get; init; }

    public required IReadOnlySet<string> CookieNames { get; init; }

    /// <summary>The request the cookies are sent with. It decides which hosts and paths match.</summary>
    public required Uri RequestUri { get; init; }

    public static BrowserSessionScope For(BrowserSessionProvider provider) => provider switch
    {
        BrowserSessionProvider.Claude => Claude,
        BrowserSessionProvider.Gemini => Gemini,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>The page where the user signs in. Claude has no account number.</summary>
    public static Uri LoginUri(BrowserSessionProvider provider, int accountIndex)
    {
        if (provider == BrowserSessionProvider.Claude)
        {
            return new Uri("https://claude.ai/login");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(accountIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(accountIndex, MaximumAccountIndex);
        return new Uri($"https://gemini.google.com/usage?authuser={accountIndex}");
    }
}
