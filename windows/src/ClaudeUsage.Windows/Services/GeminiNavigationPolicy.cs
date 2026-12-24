using System.Text.RegularExpressions;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Top-level pages the Gemini sign-in window and its silent renewal may show. Hosts are compared
/// whole, so a look-alike name never matches.
/// </summary>
internal static partial class GeminiNavigationPolicy
{
    internal const string GeminiHost = "gemini.google.com";

    private const string AccountsHost = "accounts.google.com";
    private const string RefusedSegment = "rejected";

    private static readonly HashSet<string> SignInHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        GeminiHost,
        AccountsHost,
        "myaccount.google.com",
        "gds.google.com",
        "consent.google.com",
        "accounts.youtube.com",
    };

    /// <summary>Pages of a sign-in the user performs, managed accounts included.</summary>
    internal static bool IsAllowedForSignIn(string? rawUri) =>
        IsBlank(rawUri)
        || (WebAddressPolicy.TryGetSecureHost(rawUri, out var host)
            && (SignInHosts.Contains(host)
                || RegionalAccountsHost().IsMatch(host)
                || ClaudeLoginSecurityPolicy.IsIdentityProvider(host)));

    /// <summary>A renewal shows nothing to the user, so it may only reach Gemini and Google's sign-in.</summary>
    internal static bool IsAllowedForRenewal(string? rawUri) =>
        IsBlank(rawUri)
        || (WebAddressPolicy.TryGetSecureHost(rawUri, out var host)
            && (host.Equals(GeminiHost, StringComparison.OrdinalIgnoreCase)
                || host.Equals(AccountsHost, StringComparison.OrdinalIgnoreCase)));

    internal static bool IsGeminiPage(string? rawUri) =>
        WebAddressPolicy.TryGetSecureHost(rawUri, out var host)
        && host.Equals(GeminiHost, StringComparison.OrdinalIgnoreCase);

    /// <summary>Google's page that says this browser is not allowed to sign in.</summary>
    internal static bool IsRefusal(string? rawUri) =>
        WebAddressPolicy.TryGetSecureHost(rawUri, out var host)
        && host.Equals(AccountsHost, StringComparison.OrdinalIgnoreCase)
        && new Uri(rawUri!).AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Contains(RefusedSegment, StringComparer.OrdinalIgnoreCase);

    private static bool IsBlank(string? rawUri) =>
        string.Equals(rawUri, "about:blank", StringComparison.OrdinalIgnoreCase);

    /// <summary>Google sets its session on a regional domain too, for example accounts.google.co.kr.</summary>
    [GeneratedRegex(
        @"\Aaccounts\.google\.(?:(?:com?\.)?[a-z]{2})\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RegionalAccountsHost();
}
