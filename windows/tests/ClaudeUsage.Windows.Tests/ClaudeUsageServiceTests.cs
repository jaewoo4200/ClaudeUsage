using System.ComponentModel;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

public sealed class ClaudeUsageServiceTests : IDisposable
{
    private const string Session = "sessionKey=saved-example; lastActiveOrg=team";
    private const string Candidate = "sessionKey=candidate-example";
    private const string Organizations =
        """[{"uuid": "personal", "capabilities": ["chat"]}, {"uuid": "team", "rate_limit_tier": "ultra"}]""";

    private const string Usage = """{"seven_day": {"utilization": 88}}""";

    private readonly ManualTimeProvider _time = new(UsageSamples.Now);
    private readonly FakeCookieStore _store = new() { Session = Session };
    private readonly FakeClaude _claude = new();
    private readonly HttpClient _httpClient;
    private readonly ClaudeUsageService _service;

    public ClaudeUsageServiceTests()
    {
        _httpClient = new HttpClient(_claude);
        _service = new ClaudeUsageService(_httpClient, _store, time: _time);
    }

    public void Dispose() => _httpClient.Dispose();

    [Fact]
    public async Task TheSavedSessionReadsTheActiveOrganization()
    {
        var snapshot = await _service.FetchSnapshotAsync();

        Assert.Equal("team", snapshot.Organization.Id);
        Assert.Equal("Ultra", snapshot.Organization.PlanDisplayName);
        Assert.Null(snapshot.Usage.FiveHour);
        Assert.Equal(88, snapshot.Usage.SevenDay?.Utilization);
        Assert.Equal(
            [
                "https://claude.ai/api/organizations",
                "https://claude.ai/api/organizations/team/usage",
            ],
            _claude.Requests.Select(request => request.Uri.AbsoluteUri));
        Assert.All(_claude.Requests, request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(Session, request.Headers["Cookie"]);
            Assert.Equal("https://claude.ai/", request.Headers["Referer"]);
            Assert.Equal("application/json, text/plain, */*", request.Headers["Accept"]);
            Assert.Equal(ClaudeUsageService.DefaultUserAgent, request.Headers["User-Agent"]);
        });
        Assert.Equal(Session, _store.Session);
    }

    [Fact]
    public async Task AnAccountWithoutLimitsIsASuccess()
    {
        _claude.UsageBody = "{}";

        var snapshot = await _service.FetchSnapshotAsync();

        Assert.Empty(snapshot.Usage.Counters);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task WithoutASessionNothingIsSent(string? session)
    {
        _store.Session = session;

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.NoCookie, exception.Kind);
        Assert.Empty(_claude.Requests);
        Assert.False(await _service.HasSessionAsync());
    }

    public static TheoryData<Exception> StoreFailures { get; } =
    [
        new CryptographicException("example"),
        new IOException("example"),
        new UnauthorizedAccessException("example"),
        new ArgumentException("example"),
    ];

    [Theory]
    [MemberData(nameof(StoreFailures))]
    public async Task AnUnreadableSessionMeansSigningInAgain(Exception failure)
    {
        _store.LoadFailure = failure;

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.NoCookie, exception.Kind);
        Assert.Empty(_claude.Requests);
        Assert.False(await _service.HasSessionAsync());
    }

    [Fact]
    public async Task ASavedSessionIsReportedAndSignOutRemovesIt()
    {
        Assert.True(await _service.HasSessionAsync());

        await _service.LogoutAsync();

        Assert.Null(_store.Session);
        Assert.False(await _service.HasSessionAsync());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ARefusedSavedSessionIsRemoved(HttpStatusCode statusCode)
    {
        _claude.Respond = _ => new HttpResponseMessage(statusCode);

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.AuthenticationExpired, exception.Kind);
        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Null(_store.Session);
    }

    [Theory]
    [MemberData(nameof(StoreFailures))]
    public async Task ASessionThatCannotBeRemovedIsStillReportedAsExpired(Exception failure)
    {
        _claude.Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        _store.ClearFailure = failure;

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.AuthenticationExpired, exception.Kind);
    }

    [Fact]
    public async Task ACandidateIsCheckedWithoutTouchingTheSavedSession()
    {
        var snapshot = await _service.FetchSnapshotAsync(Candidate, CancellationToken.None);

        Assert.Equal("personal", snapshot.Organization.Id);
        Assert.Equal(88, snapshot.Usage.SevenDay?.Utilization);
        Assert.All(_claude.Requests, request => Assert.Equal(Candidate, request.Headers["Cookie"]));
        Assert.Equal(0, _store.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, ClaudeUsageErrorKind.AuthenticationExpired)]
    [InlineData(HttpStatusCode.Forbidden, ClaudeUsageErrorKind.AuthenticationExpired)]
    [InlineData(HttpStatusCode.BadGateway, ClaudeUsageErrorKind.Network)]
    public async Task ARefusedCandidateLeavesTheSavedSessionAlone(
        HttpStatusCode statusCode,
        ClaudeUsageErrorKind expected)
    {
        _claude.Respond = _ => new HttpResponseMessage(statusCode);

        var exception = await Assert.ThrowsAsync<ClaudeUsageException>(
            () => _service.FetchSnapshotAsync(Candidate, CancellationToken.None));

        Assert.Equal(expected, exception.Kind);
        Assert.Equal(0, _store.Calls);
        Assert.Equal(Session, _store.Session);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sessionKey=example\r\nX-Header: injected")]
    [InlineData("sessionKey=예시")]
    public async Task AHeaderThatCannotBeSentIsRefusedLocally(string candidate)
    {
        var exception = await Assert.ThrowsAsync<ClaudeUsageException>(
            () => _service.FetchSnapshotAsync(candidate, CancellationToken.None));

        Assert.Equal(ClaudeUsageErrorKind.NoCookie, exception.Kind);
        Assert.Empty(_claude.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "HTTP 404")]
    [InlineData(HttpStatusCode.TooManyRequests, "HTTP 429")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "HTTP 503")]
    public async Task AnotherStatusIsANetworkErrorWithItsNumber(HttpStatusCode statusCode, string expected)
    {
        _claude.Respond = _ => new HttpResponseMessage(statusCode);

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.Network, exception.Kind);
        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Equal(
            "Network error: " + expected,
            new LocalizedMessage("network_error_prefix", exception.Message).Text(AppLanguage.English));
        Assert.Equal(Session, _store.Session);
    }

    [Fact]
    public async Task ALostConnectionIsExplainedByWindowsWithoutTheAddress()
    {
        var hostNotFound = new SocketException((int)SocketError.HostNotFound);
        _claude.Respond = _ => throw new HttpRequestException("claude.ai:443", hostNotFound);

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.Network, exception.Kind);
        Assert.Equal(new Win32Exception(hostNotFound.ErrorCode).Message, exception.Message);
        Assert.Equal(Session, _store.Session);
    }

    [Fact]
    public async Task AConnectionErrorWithoutASystemReasonStillHasAText()
    {
        const int UnexpectedNetworkError = 59;
        _claude.Respond = _ => throw new HttpRequestException("internal detail, see inner exception");

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.Network, exception.Kind);
        Assert.Equal(new Win32Exception(UnexpectedNetworkError).Message, exception.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARequestMayTakeTwentySeconds(bool stallsInTheBody)
    {
        const int TimeoutExpired = 1460;
        var stall = new StallingContent();
        _claude.RespondAsync = async cancellationToken =>
        {
            if (!stallsInTheBody)
            {
                await stall.WaitAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = stall };
        };
        var fetch = _service.FetchSnapshotAsync();
        await stall.Started.WaitAsync(TimeSpan.FromSeconds(5));

        _time.Advance(TimeSpan.FromSeconds(19.9));
        Assert.False(fetch.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(0.1));

        var exception = await Assert.ThrowsAsync<ClaudeUsageException>(() => fetch);
        Assert.Equal(ClaudeUsageErrorKind.Network, exception.Kind);
        Assert.Equal(new Win32Exception(TimeoutExpired).Message, exception.Message);
    }

    [Fact]
    public async Task CancellationIsNotAnError()
    {
        using var cancellation = new CancellationTokenSource();
        var stall = new StallingContent();
        _claude.RespondAsync = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = stall });
        var fetch = _service.FetchSnapshotAsync(cancellation.Token);
        await stall.Started.WaitAsync(TimeSpan.FromSeconds(5));

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);
        Assert.Equal(Session, _store.Session);
    }

    [Theory]
    [InlineData("[]", Usage)]
    [InlineData("<html>maintenance</html>", Usage)]
    [InlineData("", Usage)]
    [InlineData(Organizations, "[]")]
    [InlineData(Organizations, "null")]
    [InlineData(Organizations, "<html>maintenance</html>")]
    public async Task AnUnknownAnswerIsAnInvalidResponse(string organizations, string usage)
    {
        _claude.OrganizationsBody = organizations;
        _claude.UsageBody = usage;

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.InvalidResponse, exception.Kind);
        Assert.Equal(Session, _store.Session);
    }

    [Fact]
    public async Task AnAnswerAboveTwoMebibytesIsNotRead()
    {
        const int MaximumBytes = 2 * 1024 * 1024;
        _claude.UsageBody = "{}" + new string(' ', MaximumBytes - 2);
        Assert.NotNull(await _service.FetchSnapshotAsync());
        _claude.UsageBody += " ";

        var exception = await FailsAsync();

        Assert.Equal(ClaudeUsageErrorKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task ARedirectInsideClaudeIsFollowedWithTheSession()
    {
        _claude.Respond = request => request.RequestUri!.AbsolutePath == "/api/organizations"
            ? Redirect("/api/v2/organizations")
            : _claude.DefaultResponse(request);

        var snapshot = await _service.FetchSnapshotAsync();

        Assert.Equal("team", snapshot.Organization.Id);
        Assert.Equal(3, _claude.Requests.Count);
        Assert.All(_claude.Requests, request => Assert.Equal(Session, request.Headers["Cookie"]));
    }

    [Theory]
    [InlineData("http://claude.ai/api")]
    [InlineData("https://claude.ai.evil.example/api")]
    [InlineData("https://example.org/api")]
    [InlineData("https://claude.ai:9443/api")]
    [InlineData("https://user:password@claude.ai/api")]
    public async Task ARedirectToAnotherOriginNeverReceivesTheSession(string target)
    {
        _claude.Respond = _ => Redirect(target);

        var exception = await FailsAsync();

        Assert.False(ClaudeRedirectPolicy.Permits(new Uri(target)));
        Assert.Equal(ClaudeUsageErrorKind.Network, exception.Kind);
        Assert.Equal("HTTP 302", exception.Message);
        Assert.Equal("https://claude.ai/api/organizations", Assert.Single(_claude.Requests).Uri.AbsoluteUri);
    }

    [Fact]
    public async Task ARedirectLoopEnds()
    {
        _claude.Respond = _ => Redirect("https://claude.ai/api/organizations");

        var exception = await FailsAsync();

        Assert.Equal("HTTP 302", exception.Message);
        Assert.Equal(6, _claude.Requests.Count);
    }

    [Fact]
    public void ARedirectNeedsAKnownTarget()
    {
        Assert.True(ClaudeRedirectPolicy.Permits(new Uri("https://claude.ai/api/organizations")));
        Assert.True(ClaudeRedirectPolicy.Permits(new Uri("https://claude.ai:443/api")));
        Assert.False(ClaudeRedirectPolicy.Permits(new Uri("/api", UriKind.Relative)));
        Assert.False(ClaudeRedirectPolicy.Permits(null));
    }

    [Fact]
    public async Task TheOrganizationIdStaysOnePartOfTheAddress()
    {
        _claude.OrganizationsBody = """[{"uuid": "a/../b?c"}]""";

        _ = await _service.FetchSnapshotAsync();

        Assert.Equal(
            "https://claude.ai/api/organizations/a%2F..%2Fb%3Fc/usage",
            _claude.Requests[^1].Uri.AbsoluteUri);
    }

    private Task<ClaudeUsageException> FailsAsync() =>
        Assert.ThrowsAsync<ClaudeUsageException>(() => _service.FetchSnapshotAsync());

    private static HttpResponseMessage Redirect(string target) => new(HttpStatusCode.Found)
    {
        Headers = { Location = new Uri(target, UriKind.RelativeOrAbsolute) },
    };

    private sealed record SentRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers);

    /// <summary>Stands in for claude.ai. Nothing leaves this process.</summary>
    private sealed class FakeClaude : HttpMessageHandler
    {
        private readonly List<SentRequest> _requests = [];

        public string OrganizationsBody { get; set; } = Organizations;

        public string UsageBody { get; set; } = Usage;

        public Func<HttpRequestMessage, HttpResponseMessage>? Respond { get; set; }

        public Func<CancellationToken, Task<HttpResponseMessage>>? RespondAsync { get; set; }

        public IReadOnlyList<SentRequest> Requests => _requests;

        public HttpResponseMessage DefaultResponse(HttpRequestMessage request) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                request.RequestUri!.AbsolutePath.EndsWith("/usage", StringComparison.Ordinal)
                    ? UsageBody
                    : OrganizationsBody),
        };

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            _requests.Add(new SentRequest(
                request.Method,
                request.RequestUri!,
                request.Headers.NonValidated.ToDictionary(header => header.Key, header => header.Value.ToString())));
            return RespondAsync is { } respondAsync
                ? respondAsync(cancellationToken)
                : Task.FromResult((Respond ?? DefaultResponse)(request));
        }
    }

    /// <summary>A body that never arrives.</summary>
    private sealed class StallingContent : HttpContent
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => _started.Task;

        public Task WaitAsync(CancellationToken cancellationToken)
        {
            _started.TrySetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            WaitAsync(CancellationToken.None);

        protected override Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context,
            CancellationToken cancellationToken) => WaitAsync(cancellationToken);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class FakeCookieStore : IClaudeCookieStore
    {
        public string? Session { get; set; }

        public Exception? LoadFailure { get; set; }

        public Exception? ClearFailure { get; set; }

        public int Calls { get; private set; }

        public Task<string?> LoadAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return LoadFailure is null ? Task.FromResult(Session) : Task.FromException<string?>(LoadFailure);
        }

        public Task SaveAsync(string cookieHeader, CancellationToken cancellationToken = default)
        {
            Calls++;
            Session = cookieHeader;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            Session = null;
            return Task.CompletedTask;
        }

        public Task<bool> ClearIfMatchesAsync(
            string expectedCookieHeader,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            if (ClearFailure is not null)
            {
                return Task.FromException<bool>(ClearFailure);
            }

            var matches = Session == expectedCookieHeader;
            Session = matches ? null : Session;
            return Task.FromResult(matches);
        }
    }
}
