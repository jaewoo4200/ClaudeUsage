using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class ClaudeLoginSecurityPolicyTests
{
    [Theory]
    [InlineData("about:blank")]
    [InlineData("https://claude.ai/login")]
    [InlineData("https://auth.claude.ai/oauth/callback")]
    [InlineData("https://accounts.google.com/o/oauth2/v2/auth")]
    [InlineData("https://api.workos.com/sso/authorize/example")]
    [InlineData("https://tenant.authkit.app/login")]
    [InlineData("https://example.okta.com/app/claude/sso/saml")]
    [InlineData("https://login.microsoftonline.com/example/saml2")]
    public void NavigationAllowlist_AcceptsOnlyKnownAuthenticationOrigins(string uri)
    {
        Assert.True(ClaudeLoginSecurityPolicy.IsAllowedNavigation(uri));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a URI")]
    [InlineData("http://claude.ai/login")]
    [InlineData("https://claude.ai:8443/login")]
    [InlineData("https://claude.ai.evil.example/login")]
    [InlineData("https://accounts.google.com.evil.example/oauth")]
    [InlineData("https://example.com/login")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("javascript:alert(document.domain)")]
    [InlineData("data:text/html,unsafe")]
    [InlineData("mailto:user@example.com")]
    [InlineData("about:config")]
    public void NavigationAllowlist_BlocksExternalAndUnsafeUris(string? uri)
    {
        Assert.False(ClaudeLoginSecurityPolicy.IsAllowedNavigation(uri));
    }

    [Fact]
    public void CookieHeader_PersistsOnlyRootScopedRecognizedSessionCookies()
    {
        var cookies = new[]
        {
            Cookie("analytics", "tracking-value"),
            Cookie("sessionKey", "primary-session"),
            Cookie("sessionKey", "duplicate-is-ignored"),
            Cookie("__Secure-next-auth.session-token", "secure-alias", ".claude.ai"),
            Cookie("next-auth.session-token", "legacy-alias", "CLAUDE.AI"),
            Cookie("sessionKey", "subdomain-cookie", "preview.claude.ai"),
            Cookie("sessionKey", "wrong-path", path: "/api/auth"),
            Cookie("sessionKey", "malformed-domain", "..claude.ai"),
            Cookie("sessionkey", "wrong-case"),
            Cookie("sessionKey", "unsafe;value"),
        };

        var header = ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(cookies);

        Assert.Equal("sessionKey=primary-session", header);
        Assert.DoesNotContain("analytics", header, StringComparison.Ordinal);
        Assert.DoesNotContain("subdomain-cookie", header, StringComparison.Ordinal);
        Assert.DoesNotContain("duplicate-is-ignored", header, StringComparison.Ordinal);
    }

    [Fact]
    public void CookieHeader_ReturnsNullWhenNoValidSessionCookieExists()
    {
        var cookies = new[]
        {
            Cookie("csrf-token", "csrf"),
            Cookie("sessionKey", "wrong-domain", "attacker.example"),
            Cookie("sessionKey", "line\nbreak"),
        };

        Assert.Null(ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(cookies));
    }

    [Fact]
    public void CookieHeader_UsesEarlierSessionNamesOnlyWithoutASessionKey()
    {
        var header = ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(
        [
            Cookie("next-auth.session-token", "legacy-alias", "CLAUDE.AI"),
            Cookie("__Secure-next-auth.session-token", "secure-alias", ".claude.ai"),
        ]);

        Assert.Equal(
            "__Secure-next-auth.session-token=secure-alias; next-auth.session-token=legacy-alias",
            header);
    }

    [Theory]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e", true)]
    [InlineData("A", true)]
    [InlineData("", false)]
    [InlineData("under_score", false)]
    [InlineData("two words", false)]
    [InlineData("inject; other=1", false)]
    [InlineData("line\n", false)]
    public void CookieHeader_AddsAPlainOrganizationAfterTheSession(string organization, bool isKept)
    {
        var header = ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(
        [
            Cookie("lastActiveOrg", organization),
            Cookie("sessionKey", "session"),
        ]);

        Assert.Equal(
            isKept ? $"sessionKey=session; lastActiveOrg={organization}" : "sessionKey=session",
            header);
    }

    [Fact]
    public void CookieHeader_LimitsTheOrganizationAndNeverSavesItAlone()
    {
        var longest = new string('a', 128);

        Assert.EndsWith(longest, Header(longest), StringComparison.Ordinal);
        Assert.Equal("sessionKey=session", Header(longest + "a"));
        Assert.Null(ClaudeLoginSecurityPolicy.BuildSessionCookieHeader([Cookie("lastActiveOrg", "fixture")]));
        Assert.Equal(
            "sessionKey=session",
            ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(
            [
                Cookie("sessionKey", "session"),
                Cookie("lastActiveOrg", "foreign", "preview.claude.ai"),
            ]));

        static string? Header(string organization) =>
            ClaudeLoginSecurityPolicy.BuildSessionCookieHeader(
                [Cookie("sessionKey", "session"), Cookie("lastActiveOrg", organization)]);
    }

    [Theory]
    [InlineData("https://claude.ai/new", true)]
    [InlineData("https://claude.ai/chats?next=/login", true)]
    [InlineData("https://claude.ai/login", false)]
    [InlineData("https://claude.ai/login/verify", false)]
    [InlineData("https://claude.ai/magic-link/auth", false)]
    [InlineData("https://claude.ai/oauth/return", false)]
    [InlineData("https://accounts.google.com/v3/signin/identifier", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Capture_WaitsUntilTheSignInPagesAreLeft(string? page, bool canCapture) =>
        Assert.Equal(canCapture, ClaudeLoginSecurityPolicy.CanCapture(page));

    [Theory]
    [InlineData("accounts.google.com", true)]
    [InlineData("tenant.okta.com", true)]
    [InlineData("claude.ai", false)]
    [InlineData("notokta.com", false)]
    public void IdentityProviders_AreKnownHostsOnly(string host, bool isProvider) =>
        Assert.Equal(isProvider, ClaudeLoginSecurityPolicy.IsIdentityProvider(host));

    private static ClaudeLoginCookieCandidate Cookie(
        string name,
        string value,
        string domain = "claude.ai",
        string path = "/") => new(name, value, domain, path);
}
