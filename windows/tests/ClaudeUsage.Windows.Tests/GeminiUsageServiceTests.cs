using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class GeminiUsageServiceTests
{
    private const string UsageResponse =
        """
        )]}'
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":{"subscriptionTier":"TIER1",
          "pools":[{"poolType":"GXU_WEEKLY","percentageUsed":0.31}]}}}}}]
        """;

    private const string Rotation = "SID=renewed; Domain=.google.com; Path=/; Secure";
    private static readonly GeminiWebSession Session = new("SID=fixture", 0);

    [Fact]
    public async Task TheRequestCarriesTheSessionOnlyInTheCookieHeader()
    {
        var handler = new FixtureHandler(UsageResponse);
        using var service = new GeminiUsageService(handler);

        await service.FetchAsync(new GeminiWebSession("SID=fixture; __Secure-1PSID=fixture2", 1));
        await service.FetchAsync(Session);

        var (other, first) = (handler.Requests[0], handler.Requests[1]);
        Assert.Equal(HttpMethod.Get, other.Method);
        Assert.Equal(GeminiProtocol.RequestUri(1), other.RequestUri);
        Assert.Null(other.Content);
        Assert.DoesNotContain("fixture", other.RequestUri!.AbsoluteUri);
        Assert.Equal("SID=fixture; __Secure-1PSID=fixture2", Header(other, "Cookie"));
        Assert.Equal("1", Header(other, "X-Goog-AuthUser"));
        Assert.Equal("application/json", Header(other, "Accept"));
        Assert.Equal("https://gemini.google.com/usage", Header(other, "Referer"));
        Assert.Matches(@"^ClaudeUsage-Windows/\d+\.\d+\.\d+$", Header(other, "User-Agent"));
        Assert.False(first.Headers.Contains("X-Goog-AuthUser"));
        Assert.DoesNotContain("authuser", first.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task HTTP200AuthenticationErrorCannotRenewSession()
    {
        using var service = new GeminiUsageService(new FixtureHandler(
            """
            [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},
              "errors":[{"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":16}}}]}]
            """,
            cookies: [Rotation]));

        await AssertFailsAsync(service.FetchAsync(Session), GeminiUsageError.AuthExpired);
    }

    [Fact]
    public async Task RenewalOnlyAccompaniesValidUsage()
    {
        using var service = new GeminiUsageService(new FixtureHandler(UsageResponse, cookies: [Rotation]));

        var result = await service.FetchAsync(Session);

        Assert.Equal(31, result.Usage.PrimaryUtilization);
        Assert.Equal("SID=renewed", result.Session.Cookie);

        using var challenged = new GeminiUsageService(
            new FixtureHandler("<html>Challenge</html>", cookies: [Rotation]));
        await AssertFailsAsync(challenged.FetchAsync(Session), GeminiUsageError.RequestRejected);
    }

    [Fact]
    public async Task SeveralSetCookieHeadersStaySeparateDespiteTheCommaInADate()
    {
        using var service = new GeminiUsageService(new FixtureHandler(
            UsageResponse,
            cookies:
            [
                "SIDCC=one; Expires=Sat, 15-Jan-2028 08:00:00 GMT; Domain=.google.com; Path=/; Secure",
                "SID=two; Expires=Sat, 15 Jan 2028 08:00:00 GMT; Domain=.google.com; Path=/; Secure",
            ]), new ManualTimeProvider(GeminiFixture.Start));

        var result = await service.FetchAsync(Session);

        Assert.Equal("SID=two; SIDCC=one", result.Session.Cookie);
    }

    [Theory]
    [InlineData(204, GeminiUsageError.Network)]
    [InlineData(300, GeminiUsageError.Network)]
    [InlineData(302, GeminiUsageError.RequestRejected)]
    [InlineData(399, GeminiUsageError.RequestRejected)]
    [InlineData(400, GeminiUsageError.Network)]
    [InlineData(401, GeminiUsageError.AuthExpired)]
    [InlineData(403, GeminiUsageError.RequestRejected)]
    [InlineData(429, GeminiUsageError.RateLimited)]
    [InlineData(500, GeminiUsageError.Network)]
    public async Task HTTPFailuresDoNotBecomeZeroOrLeakBodies(int status, GeminiUsageError expected)
    {
        using var service = new GeminiUsageService(new FixtureHandler("private body", status, [Rotation]));

        var failure = await AssertFailsAsync(service.FetchAsync(Session), expected);

        Assert.DoesNotContain("private body", failure.ToString());
        Assert.DoesNotContain("fixture", failure.ToString());
    }

    [Fact]
    public async Task AnOversizedAnswerIsRefusedWhileItIsRead()
    {
        const int limit = 1024 * 1024;
        var largest = UsageResponse + new string(' ', limit - Encoding.UTF8.GetByteCount(UsageResponse));
        using var accepted = new GeminiUsageService(new FixtureHandler(largest));
        using var refused = new GeminiUsageService(new FixtureHandler(largest + " "));

        Assert.Equal(31, (await accepted.FetchAsync(Session)).Usage.PrimaryUtilization);
        await AssertFailsAsync(refused.FetchAsync(Session), GeminiUsageError.ResponseChanged);
    }

    [Fact]
    public async Task ABrokenConnectionIsANetworkFailure()
    {
        using var offline = new GeminiUsageService(new FixtureHandler(
            _ => throw new HttpRequestException("offline")));
        using var cutOff = new GeminiUsageService(new FixtureHandler(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream()) })));

        await AssertFailsAsync(offline.FetchAsync(Session), GeminiUsageError.Network);
        await AssertFailsAsync(cutOff.FetchAsync(Session), GeminiUsageError.Network);
    }

    [Fact]
    public async Task ASlowAnswerIsANetworkFailureAfterTwentySeconds()
    {
        var time = new ManualTimeProvider(GeminiFixture.Start);
        using var service = new GeminiUsageService(new FixtureHandler(NeverAnswerAsync), time);
        var fetch = service.FetchAsync(Session);

        time.Advance(TimeSpan.FromSeconds(19.9));
        await Task.Delay(20);
        Assert.False(fetch.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(0.1));

        await AssertFailsAsync(fetch, GeminiUsageError.Network);
    }

    [Fact]
    public async Task ACallersCancellationIsPassedOn()
    {
        using var service = new GeminiUsageService(new FixtureHandler(NeverAnswerAsync));
        using var caller = new CancellationTokenSource();
        var fetch = service.FetchAsync(Session, caller.Token);

        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);
    }

    [Fact]
    public void TheOwnHandlerKeepsNoCookiesAndFollowsNoRedirect()
    {
        using var handler = GeminiUsageService.CreateHandler();

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.Equal(DecompressionMethods.All, handler.AutomaticDecompression);
        Assert.Equal(TimeSpan.FromMinutes(5), handler.PooledConnectionLifetime);
    }

    private static string Header(HttpRequestMessage request, string name) =>
        string.Join(", ", request.Headers.GetValues(name));

    private static async Task<GeminiUsageException> AssertFailsAsync(Task fetch, GeminiUsageError expected)
    {
        var exception = await Assert.ThrowsAsync<GeminiUsageException>(() => fetch);
        Assert.Equal(expected, exception.Error);
        return exception;
    }

    private static async Task<HttpResponseMessage> NeverAnswerAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("Not reachable.");
    }

    private sealed class FixtureHandler(Func<CancellationToken, Task<HttpResponseMessage>> answer)
        : HttpMessageHandler
    {
        public FixtureHandler(string body, int status = 200, string[]? cookies = null)
            : this(_ => Task.FromResult(CreateResponse(body, status, cookies ?? [])))
        {
        }

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return answer(cancellationToken);
        }

        private static HttpResponseMessage CreateResponse(string body, int status, string[] cookies)
        {
            var response = new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            foreach (var cookie in cookies)
            {
                response.Headers.TryAddWithoutValidation("Set-Cookie", cookie);
            }

            return response;
        }
    }

    private sealed class BrokenStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new IOException("connection reset");
    }
}
