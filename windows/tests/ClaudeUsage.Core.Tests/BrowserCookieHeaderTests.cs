using ClaudeUsage.Core.Browser;
using static ClaudeUsage.Core.Tests.BrowserSessionTestData;

namespace ClaudeUsage.Core.Tests;

public sealed class BrowserCookieHeaderTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DomainHostPathExpiryAndNameBoundariesAreEnforced()
    {
        BrowserCookieRecord[] records =
        [
            Cookie("SID", "valid"),
            Cookie("HSID", "hostOnlyRoot", isHostOnly: true),
            Cookie("SSID", "wrongHost", domain: "accounts.google.com"),
            Cookie("APISID", "suffixAttack", domain: "notgoogle.com"),
            Cookie("SAPISID", "expired", expires: DateTimeOffset.FromUnixTimeSeconds(1)),
            Cookie("SIDCC", "wrongPath", path: "/usage"),
            Cookie("__Secure-1PSID", "invalidPath", path: "/_/Bard"),
            Cookie("__Secure-3PSID", "hostOnlyGemini", domain: "gemini.google.com", isHostOnly: true),
            Cookie("__Secure-1PSIDTS", "inject; X=bad"),
            Cookie("__Secure-3PSIDTS", "inject\r\nX: bad"),
            Cookie("tracking", "unrelated"),
        ];

        Assert.Equal(
            "SID=valid; __Secure-3PSID=hostOnlyGemini",
            BrowserCookieHeader.Build(records, BrowserSessionProvider.Gemini, Now));
        AssertError(
            BrowserSessionError.NoSession,
            BrowserSessionProvider.Gemini,
            Cookie("SID", isHostOnly: true));
    }

    [Fact]
    public void ClaudeSessionAndOrganizationStayWithinClaude()
    {
        BrowserCookieRecord[] records =
        [
            Cookie("sessionKey", ClaudeSession, domain: "claude.ai"),
            Cookie("lastActiveOrg", "organization-fixture", domain: "claude.ai"),
            Cookie("sessionKey", "foreign", domain: "evil.claude.ai"),
            Cookie("SID", "googleCredential"),
            Cookie("tracking", "discard", domain: "claude.ai"),
        ];

        Assert.Equal(
            "lastActiveOrg=organization-fixture; sessionKey=" + ClaudeSession,
            BrowserCookieHeader.Build(records, BrowserSessionProvider.Claude, Now));
        AssertError(
            BrowserSessionError.NoSession,
            BrowserSessionProvider.Claude,
            Cookie("sessionKey", "invalid", domain: "claude.ai"));
    }

    [Fact]
    public void ConflictingSessionsAreRefusedInsteadOfPickingAnAccount()
    {
        AssertError(
            BrowserSessionError.Ambiguous,
            BrowserSessionProvider.Gemini,
            Cookie("SID", "one"),
            Cookie("SID", "two"));
        Assert.Equal(
            "SID=fixture",
            BrowserCookieHeader.Build([Cookie("SID"), Cookie("SID")], BrowserSessionProvider.Gemini, Now));
    }

    [Theory]
    [InlineData(".google.com", "/", true)]
    [InlineData("GOOGLE.com", "/_", true)]
    [InlineData("google.com", "/_/", true)]
    [InlineData("google.com", "/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery", true)]
    [InlineData("google.com", "/_/BardChat", false)]
    [InlineData("google.com", "_/", false)]
    [InlineData("google.com", "", false)]
    [InlineData("google.com.evil.example", "/", false)]
    public void DomainDotsAndPathSegmentsAreCompared(string domain, string path, bool isAccepted)
    {
        var record = Cookie("SID", domain: domain, path: path);

        if (isAccepted)
        {
            Assert.Equal("SID=fixture", BrowserCookieHeader.Build([record], BrowserSessionProvider.Gemini, Now));
        }
        else
        {
            AssertError(BrowserSessionError.NoSession, BrowserSessionProvider.Gemini, record);
        }
    }

    [Fact]
    public void ACookieExpiresAtItsExactTime()
    {
        AssertError(BrowserSessionError.NoSession, BrowserSessionProvider.Gemini, Cookie("SID", expires: Now));
        Assert.Equal(
            "SID=fixture",
            BrowserCookieHeader.Build(
                [Cookie("SID", expires: Now.AddTicks(1))], BrowserSessionProvider.Gemini, Now));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a,b")]
    [InlineData("a\"b")]
    [InlineData("a\\b")]
    [InlineData("a\u007fb")]
    [InlineData("한글")]
    public void AValueThatCannotStayInOneHeaderFieldIsDropped(string value) =>
        AssertError(BrowserSessionError.NoSession, BrowserSessionProvider.Gemini, Cookie("SID", value));

    [Fact]
    public void ValueAndHeaderSizesAreLimited()
    {
        var longest = new string('a', 16_384);

        Assert.Equal(
            "SID=" + longest,
            BrowserCookieHeader.Build([Cookie("SID", longest)], BrowserSessionProvider.Gemini, Now));
        AssertError(BrowserSessionError.NoSession, BrowserSessionProvider.Gemini, Cookie("SID", longest + "a"));
        AssertError(
            BrowserSessionError.NoSession,
            BrowserSessionProvider.Gemini,
            Cookie("SID", longest),
            Cookie("HSID", longest));
    }

    [Theory]
    [InlineData("SID", true)]
    [InlineData("__Secure-1PSID", true)]
    [InlineData("__Secure-3PSID", true)]
    [InlineData("__Secure-1PSIDTS", false)]
    [InlineData("HSID", false)]
    public void GeminiNeedsAPrimarySessionCookie(string name, bool isAccepted)
    {
        if (isAccepted)
        {
            Assert.Equal(
                name + "=fixture",
                BrowserCookieHeader.Build([Cookie(name)], BrowserSessionProvider.Gemini, Now));
        }
        else
        {
            AssertError(BrowserSessionError.NoSession, BrowserSessionProvider.Gemini, Cookie(name));
        }
    }

    [Theory]
    [InlineData(0, "https://gemini.google.com/usage?authuser=0")]
    [InlineData(9, "https://gemini.google.com/usage?authuser=9")]
    public void TheGeminiSignInAddressKeepsTheAccountNumber(int accountIndex, string expected)
    {
        Assert.Equal(expected, BrowserSessionScope.LoginUri(BrowserSessionProvider.Gemini, accountIndex).AbsoluteUri);
        Assert.Equal(
            "https://claude.ai/login",
            BrowserSessionScope.LoginUri(BrowserSessionProvider.Claude, accountIndex).AbsoluteUri);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public void AnAccountNumberOutsideTheRangeIsRefused(int accountIndex) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BrowserSessionScope.LoginUri(BrowserSessionProvider.Gemini, accountIndex));

    private static void AssertError(
        BrowserSessionError expected,
        BrowserSessionProvider provider,
        params BrowserCookieRecord[] records) =>
        Assert.Equal(
            expected,
            Assert.Throws<BrowserSessionException>(() =>
                BrowserCookieHeader.Build(records, provider, Now)).Error);
}
