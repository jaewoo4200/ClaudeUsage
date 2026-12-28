using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Core.Tests;

public sealed class BrowserManualSessionTests
{
    private const string ClaudePrefix = "sk-ant-sid";
    private const string ClaudeValue = ClaudePrefix + "01-fixture_fixture-fixture";

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(4096, true)]
    [InlineData(4097, false)]
    public void ClaudeSessionLengthHasInclusiveLimits(int length, bool isAccepted)
    {
        var value = ClaudePrefix + new string('a', length - ClaudePrefix.Length);

        var header = BrowserManualSession.ToCookieHeader(BrowserSessionProvider.Claude, value);

        Assert.Equal(isAccepted ? "sessionKey=" + value : null, header);
    }

    [Fact]
    public void ClaudeAcceptsTheNamePrefixAndSurroundingSpace()
    {
        var value = ClaudePrefix + "01-Fixture_Fixture-0123456789";

        Assert.Equal(
            "sessionKey=" + value,
            BrowserManualSession.ToCookieHeader(BrowserSessionProvider.Claude, $" \r\nsessionKey={value}\n"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("sessionKey=")]
    [InlineData("sk-ant-api03-fixturefixturefixturefixture")]
    [InlineData("sk-ant-sid01-fixturefixturefixture; lastActiveOrg=fixture")]
    [InlineData("curl https://claude.ai -H 'Cookie: sessionKey=sk-ant-sid01-fixturefixturefixture'")]
    [InlineData("sk-ant-sid01-fixture\r\nX-Injected: fixture-fixture")]
    [InlineData("sk-ant-sid01-픽스처fixturefixturefixture")]
    [InlineData("google-token")]
    [InlineData("sk-ant-api03-secret")]
    [InlineData("sessionKey= " + ClaudeValue)]
    [InlineData("sessionKey=sessionKey=" + ClaudeValue)]
    [InlineData("SessionKey=" + ClaudeValue)]
    [InlineData("Cookie: sessionKey=" + ClaudeValue)]
    [InlineData("lastActiveOrg=team; sessionKey=" + ClaudeValue)]
    [InlineData(ClaudeValue + "+/=")]
    public void ClaudeRefusesAnythingButOneSessionValue(string input) =>
        Assert.Null(BrowserManualSession.ToCookieHeader(BrowserSessionProvider.Claude, input));

    [Fact]
    public void GeminiKeepsOnlyKnownNamesAndTheFirstOfEach() =>
        Assert.Equal(
            "SID=one; HSID=two=x",
            BrowserManualSession.ToCookieHeader(
                BrowserSessionProvider.Gemini,
                " Cookie: NID=drop; SID=one ;SID=other; broken; HSID=two=x; SSID= "));

    [Theory]
    [InlineData("")]
    [InlineData("HSID=fixture")]
    [InlineData("SID=")]
    [InlineData("SID=fix\r\nX: bad")]
    [InlineData("SID=fixture\n")]
    [InlineData("SID=픽스처")]
    [InlineData("SID=fixture\u007f")]
    public void GeminiRefusesInputWithoutAUsableSession(string input) =>
        Assert.Null(BrowserManualSession.ToCookieHeader(BrowserSessionProvider.Gemini, input));

    [Fact]
    public void GeminiInputSizeIsLimited()
    {
        var longest = "SID=" + new string('a', 32_768 - 4);

        Assert.Equal(longest, BrowserManualSession.ToCookieHeader(BrowserSessionProvider.Gemini, longest));
        Assert.Null(BrowserManualSession.ToCookieHeader(BrowserSessionProvider.Gemini, longest + "a"));
    }
}
