using System.Text.RegularExpressions;

namespace ClaudeUsage.Windows.Services;

internal readonly record struct ClaudeLoginCookieCandidate(
    string Name,
    string Value,
    string? Domain,
    string? Path);

internal static partial class ClaudeLoginSecurityPolicy
{
    private const string SessionKeyName = "sessionKey";
    private const string OrganizationName = "lastActiveOrg";

    // claude.ai has used these names for its session. They count only without a sessionKey.
    private static readonly string[] SessionAliasNames =
    [
        "__Secure-next-auth.session-token",
        "next-auth.session-token",
    ];

    // The session is not complete while one of these pages is open.
    private static readonly string[] SignInPathParts = ["/login", "/auth", "/oauth", "/signin"];

    // These are top-level authentication pages, not subresource hosts. Claude's
    // own origin remains available for email sign-in and the OAuth/SAML return.
    private static readonly HashSet<string> ExactAuthenticationHosts = new(
        StringComparer.OrdinalIgnoreCase)
    {
        "accounts.google.com",
        "api.workos.com",
        "appleid.apple.com",
        "login.microsoftonline.com",
        "sso.jumpcloud.com",
    };

    // Claude supports organization-managed SSO. Limit those navigations to
    // well-known hosted IdP zones while still allowing each customer's tenant.
    private static readonly string[] AuthenticationHostZones =
    [
        "authkit.app",
        "duosecurity.com",
        "okta.com",
        "okta-emea.com",
        "oktapreview.com",
        "onelogin.com",
        "pingone.com",
        "pingone.eu",
        "pingone.asia",
        "pingone.ca",
    ];

    public static bool IsAllowedNavigation(string? rawUri) =>
        string.Equals(rawUri, "about:blank", StringComparison.OrdinalIgnoreCase)
        || (WebAddressPolicy.TryGetSecureHost(rawUri, out var host)
            && (WebAddressPolicy.IsHostOrSubdomain(host, "claude.ai") || IsIdentityProvider(host)));

    /// <summary>True for a host where a person or an organization signs in to other sites.</summary>
    public static bool IsIdentityProvider(string host) =>
        ExactAuthenticationHosts.Contains(host)
        || AuthenticationHostZones.Any(zone => WebAddressPolicy.IsHostOrSubdomain(host, zone));

    /// <summary>
    /// False while the open page is part of signing in. claude.ai sets its cookies before the last
    /// step, and the organization is chosen only after it.
    /// </summary>
    public static bool CanCapture(string? currentPage) =>
        Uri.TryCreate(currentPage, UriKind.Absolute, out var uri)
        && !SignInPathParts.Any(part => uri.AbsolutePath.Contains(part, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Keeps the session and the organization last used, and nothing else the site stored.
    /// Null without a session.
    /// </summary>
    public static string? BuildSessionCookieHeader(
        IEnumerable<ClaudeLoginCookieCandidate> cookies)
    {
        ArgumentNullException.ThrowIfNull(cookies);

        var values = cookies
            .Where(cookie => IsClaudeCookie(cookie) && IsSafeCookieValue(cookie.Value))
            .DistinctBy(cookie => cookie.Name, StringComparer.Ordinal)
            .ToDictionary(cookie => cookie.Name, cookie => cookie.Value, StringComparer.Ordinal);
        string[] sessionNames = values.ContainsKey(SessionKeyName)
            ? [SessionKeyName]
            : [.. SessionAliasNames.Where(values.ContainsKey)];
        if (sessionNames.Length == 0)
        {
            return null;
        }

        string[] organizationNames =
            values.TryGetValue(OrganizationName, out var organization)
                && OrganizationId().IsMatch(organization)
                    ? [OrganizationName]
                    : [];
        return string.Join("; ", sessionNames.Concat(organizationNames).Select(name => $"{name}={values[name]}"));
    }

    private static bool IsClaudeCookie(ClaudeLoginCookieCandidate cookie) =>
        (string.Equals(cookie.Domain, "claude.ai", StringComparison.OrdinalIgnoreCase)
            || string.Equals(cookie.Domain, ".claude.ai", StringComparison.OrdinalIgnoreCase))
        && string.Equals(cookie.Path, "/", StringComparison.Ordinal);

    private static bool IsSafeCookieValue(string value) =>
        !string.IsNullOrEmpty(value)
        && !value.Contains('\r')
        && !value.Contains('\n')
        && !value.Contains(';');

    [GeneratedRegex(@"\A[0-9A-Za-z-]{1,128}\z", RegexOptions.CultureInvariant)]
    private static partial Regex OrganizationId();
}
