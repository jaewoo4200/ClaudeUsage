using System.Text.Json;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class GeminiWebSessionTests
{
    private const string Rotation = "__Secure-1PSID=rotated; Domain=.google.com; Path=/; Secure; HttpOnly";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private static readonly GeminiWebSession Session = new("SID=fixture; __Secure-1PSID=original", 2);

    [Fact]
    public void SessionRenewalIsRestrictedAndPreservesAccount()
    {
        var renewed = Renew(Session, Rotation);

        Assert.Equal("SID=fixture; __Secure-1PSID=rotated", renewed.Cookie);
        Assert.Equal(2, renewed.AccountIndex);
        Assert.Equal(renewed, Renew(renewed, Rotation));
        Assert.Same(Session, Session.Renewed(302, GeminiProtocol.QueryUri, [Rotation], Now));
        Assert.Same(Session, Session.Renewed(200, new Uri("https://accounts.google.com/"), [Rotation], Now));
        Assert.Same(Session, Session.Renewed(200, new Uri("http://gemini.google.com/"), [Rotation], Now));
        Assert.Equal(
            "SID=fixture",
            Renew(Session, "__Secure-1PSID=gone; Domain=.google.com; Path=/; Secure; Max-Age=0").Cookie);
    }

    [Theory]
    [InlineData("analytics=discard; Domain=.google.com; Path=/; Secure")]
    [InlineData("SID=invalid; Domain=.example.com; Path=/; Secure")]
    [InlineData("SID=invalid; Domain=accounts.google.com; Path=/; Secure")]
    [InlineData("SID=invalid; Domain=.google.com; Path=/other; Secure")]
    [InlineData("SID=invalid; Domain=.google.com; Path=/_/Bard; Secure")]
    [InlineData("SID=invalid; Domain=.google.com; Path=/")]
    [InlineData("SID=invalid; Domain=.gemini.google.com.evil.example; Path=/; Secure")]
    [InlineData("SID; Domain=.google.com; Path=/; Secure")]
    [InlineData("")]
    public void ForeignOrIncompleteCookiesChangeNothing(string header) =>
        Assert.Equal(Session, Renew(Session, header));

    [Theory]
    [InlineData("SID=new; Secure")]
    [InlineData("SID=new; secure; domain=GOOGLE.com; path=/_/BardChatUi")]
    [InlineData("SID=new; Secure; Path=/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery")]
    [InlineData("SID=new; Secure; Path=/; Expires=Fri, 15-Jan-2027 08:00:01 GMT")]
    [InlineData("SID=new; Secure; Path=/; Expires=Fri, 15 Jan 2027 08:00:01 GMT")]
    [InlineData("SID=new; Secure; Path=/; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Max-Age=60")]
    [InlineData("SID=new; Secure; Path=/; Expires=someday")]
    public void ACookieForTheUsageRequestIsTaken(string header) =>
        Assert.Equal("SID=new; __Secure-1PSID=original", Renew(Session, header).Cookie);

    [Theory]
    [InlineData("SID=; Secure; Path=/")]
    [InlineData("SID=old; Secure; Path=/; Max-Age=-1")]
    [InlineData("SID=old; Secure; Path=/; Max-Age=0; Expires=Fri, 15 Jan 2027 08:00:01 GMT")]
    [InlineData("SID=old; Secure; Path=/; Expires=Fri, 15 Jan 2027 08:00:00 GMT")]
    [InlineData("SID=old; Secure; Path=/; Expires=Thu, 01-Jan-70 00:00:10 GMT")]
    public void AnEmptyOrExpiredCookieIsRemoved(string header) =>
        Assert.Equal("__Secure-1PSID=original", Renew(Session, header).Cookie);

    [Fact]
    public void SeveralHeadersAreAppliedInOrderAndKeepTheRecoveryBinding()
    {
        var id = Guid.NewGuid();
        var session = new GeminiWebSession("SID=a; SIDCC=b", 0, id, "scope");

        var renewed = session.Renewed(
            200,
            GeminiProtocol.QueryUri,
            [
                "SIDCC=c; Expires=Sat, 15-Jan-2028 08:00:00 GMT; Path=/; Domain=.google.com; Secure; SameSite=none",
                "__Secure-1PSIDTS=d; Path=/; Domain=.google.com; Secure",
                "SIDCC=e; Path=/; Domain=.google.com; Secure",
            ],
            Now);

        Assert.Equal("SID=a; SIDCC=e; __Secure-1PSIDTS=d", renewed.Cookie);
        Assert.Equal(id, renewed.RecoveryId);
        Assert.Equal("scope", renewed.RecoveryScope);
    }

    [Fact]
    public void RemovingTheLastSessionCookieIsAnInvalidSession()
    {
        var session = new GeminiWebSession("SID=a; SIDCC=b", 0);

        var exception = Assert.Throws<GeminiUsageException>(() => Renew(session, "SID=; Secure; Path=/"));

        Assert.Equal(GeminiUsageError.InvalidCookie, exception.Error);
    }

    [Fact]
    public void SessionValidationKeepsOnlyTheNeededCookies()
    {
        var session = new GeminiWebSession(
            "Cookie: SID=fixture; analytics=discard; __Secure-1PSID=fixture2; SID=second; HSID=; =x; SSID=a=b",
            1);

        Assert.Equal("SID=fixture; __Secure-1PSID=fixture2; SSID=a=b", session.Cookie);
        Assert.Equal(1, session.AccountIndex);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("random=value", 0)]
    [InlineData("SIDCC=not-a-primary-cookie", 0)]
    [InlineData("sid=fixture", 0)]
    [InlineData("SID=fixture\r\nX-Injected: yes", 0)]
    [InlineData("SID=fixture\n", 0)]
    [InlineData("SID=fixture\0", 0)]
    [InlineData("SID=fixture\u007f", 0)]
    [InlineData("SID=f\u00e9", 0)]
    [InlineData("SID=fixture", -1)]
    [InlineData("SID=fixture", 10)]
    [InlineData(null, 0)]
    public void UnusableHeadersAndAccountsAreRejected(string? cookie, int accountIndex)
    {
        var exception = Assert.Throws<GeminiUsageException>(
            () => new GeminiWebSession(cookie!, accountIndex));

        Assert.Equal(GeminiUsageError.InvalidCookie, exception.Error);
    }

    [Fact]
    public void TheHeaderMayBe32KilobytesButNotMore()
    {
        var longest = "SID=" + new string('a', 32_768 - 4);

        Assert.Equal(longest, new GeminiWebSession(longest, 0).Cookie);
        Assert.Throws<GeminiUsageException>(() => new GeminiWebSession(longest + "a", 0));
    }

    [Fact]
    public void RequestsAreScopedToGemini()
    {
        var other = GeminiProtocol.RequestUri(1);
        var query = Query(other);

        Assert.Equal("https", other.Scheme);
        Assert.Equal("gemini.google.com", other.Host);
        Assert.Equal("/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery", other.AbsolutePath);
        Assert.Equal("1", query["authuser"]);
        Assert.Equal("2/dWbCvkVB0X16r9NPnxifeOAAqdCqMf0xeWvau9yPy7g=", query["query_signature"]);
        using var variables = JsonDocument.Parse(query["variables"]);
        Assert.Equal(
            "GEMINI_USAGE_SETTINGS_UPGRADE_BANNER",
            variables.RootElement.GetProperty("g1Request").GetProperty("entrypoints")[0].GetString());
        Assert.Equal(
            0,
            variables.RootElement
                .GetProperty("workspaceRequest")
                .GetProperty("recommendationsForSurfaceRequests")
                .GetArrayLength());
        Assert.DoesNotContain("authuser", GeminiProtocol.RequestUri(0).AbsoluteUri);
    }

    [Fact]
    public void LegacySessionsDecodeWithoutGrantingRecovery()
    {
        var session = GeminiWebSession.FromJson("""{"cookie":"SID=legacy","accountIndex":0}""");

        Assert.Equal("SID=legacy", session.Cookie);
        Assert.Null(session.RecoveryId);
        Assert.Null(session.RecoveryScope);
    }

    [Fact]
    public void ASavedSessionKeepsItsBindingAndItsFieldNames()
    {
        var session = new GeminiWebSession("SID=a", 3, Guid.NewGuid(), "scope");

        var json = session.ToJson();

        Assert.Equal(session, GeminiWebSession.FromJson(json));
        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            ["accountIndex", "cookie", "recoveryID", "recoveryScope"],
            document.RootElement.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal(new GeminiWebSession("SID=a", 3), session.WithoutRecovery());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"cookie":null,"accountIndex":0}""")]
    [InlineData("""{"cookie":"SID=a"}""")]
    [InlineData("""{"cookie":"SID=a","accountIndex":"0"}""")]
    [InlineData("""{"cookie":"analytics=a","accountIndex":0}""")]
    public void ADamagedSavedSessionIsNotAccepted(string json) =>
        Assert.ThrowsAny<Exception>(() => GeminiWebSession.FromJson(json));

    [Fact]
    public void TheCookieNeverAppearsInText()
    {
        var fetch = new GeminiUsageFetch(new GeminiUsageData(null, null, null), Session);

        Assert.DoesNotContain("fixture", Session.ToString());
        Assert.DoesNotContain("fixture", fetch.ToString());
    }

    private static GeminiWebSession Renew(GeminiWebSession session, string header) =>
        session.Renewed(200, GeminiProtocol.QueryUri, [header], Now);

    private static Dictionary<string, string> Query(Uri uri) => uri.Query
        .TrimStart('?')
        .Split('&')
        .Select(part => part.Split('=', 2))
        .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
}
