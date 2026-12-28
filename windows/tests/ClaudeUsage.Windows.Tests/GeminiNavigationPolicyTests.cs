using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class GeminiNavigationPolicyTests
{
    [Theory]
    [InlineData("https://gemini.google.com/usage?authuser=0")]
    [InlineData("https://accounts.google.com/v3/signin/identifier")]
    [InlineData("https://myaccount.google.com/")]
    [InlineData("https://gds.google.com/web/chip")]
    [InlineData("https://consent.google.com/ml")]
    [InlineData("https://accounts.youtube.com/accounts/SetSID")]
    [InlineData("https://accounts.google.co.kr/accounts/SetSID")]
    [InlineData("https://accounts.google.de/accounts/SetSID")]
    [InlineData("https://accounts.google.com.au/accounts/SetSID")]
    [InlineData("https://tenant.okta.com/app/google/sso/saml")]
    [InlineData("https://login.microsoftonline.com/common/saml2")]
    [InlineData("about:blank")]
    public void SignInPagesAreAllowed(string uri) =>
        Assert.True(GeminiNavigationPolicy.IsAllowedForSignIn(uri));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://gemini.google.com/usage")]
    [InlineData("https://gemini.google.com:8443/usage")]
    [InlineData("https://user@accounts.google.com/")]
    [InlineData("https://gemini.google.com.evil.example/")]
    [InlineData("https://accounts.google.com.evil.example/")]
    [InlineData("https://accounts.google.evil/")]
    [InlineData("https://accounts.google.co.evil/")]
    [InlineData("https://evil-accounts.google.com/")]
    [InlineData("https://sub.gemini.google.com/")]
    [InlineData("https://notokta.com/")]
    [InlineData("https://www.google.com/search?q=gemini.google.com")]
    [InlineData("https://claude.ai/login")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("javascript:alert(1)")]
    [InlineData("edge://settings")]
    public void EveryOtherPageIsBlocked(string? uri)
    {
        Assert.False(GeminiNavigationPolicy.IsAllowedForSignIn(uri));
        Assert.False(GeminiNavigationPolicy.IsAllowedForRenewal(uri));
    }

    [Theory]
    [InlineData("https://gemini.google.com/usage", true)]
    [InlineData("https://accounts.google.com/ServiceLogin", true)]
    [InlineData("https://myaccount.google.com/", false)]
    [InlineData("https://accounts.google.co.kr/", false)]
    [InlineData("https://tenant.okta.com/", false)]
    public void ASilentRenewalReachesOnlyTwoHosts(string uri, bool isAllowed) =>
        Assert.Equal(isAllowed, GeminiNavigationPolicy.IsAllowedForRenewal(uri));

    [Theory]
    [InlineData("https://gemini.google.com/app", true)]
    [InlineData("https://accounts.google.com/", false)]
    [InlineData("http://gemini.google.com/app", false)]
    public void OnlyTheGeminiHostCountsAsSignedInPage(string uri, bool isGemini) =>
        Assert.Equal(isGemini, GeminiNavigationPolicy.IsGeminiPage(uri));

    [Theory]
    [InlineData("https://accounts.google.com/v3/signin/rejected?rrk=46", true)]
    [InlineData("https://accounts.google.com/signin/rejected", true)]
    [InlineData("https://accounts.google.com/signin?next=rejected", false)]
    [InlineData("https://gemini.google.com/rejected", false)]
    [InlineData(null, false)]
    public void GooglesRefusalPageIsRecognized(string? uri, bool isRefusal) =>
        Assert.Equal(isRefusal, GeminiNavigationPolicy.IsRefusal(uri));
}
