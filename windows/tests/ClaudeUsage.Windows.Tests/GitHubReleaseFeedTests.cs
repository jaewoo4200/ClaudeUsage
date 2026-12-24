using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class GitHubReleaseFeedTests
{
    [Fact]
    public async Task TheRequestNamesTheAppAndCarriesNoSession()
    {
        var handler = new StubHandler(_ => Json("[{\"tag_name\":\"windows-v1.9.0\"}]"));
        using var feed = new GitHubReleaseFeed("1.8.2", handler);

        var releases = await feed.FetchAsync(CancellationToken.None);

        Assert.Equal("windows-v1.9.0", Assert.Single(releases).TagName);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            "https://api.github.com/repos/jaewoo4200/ClaudeUsage/releases?per_page=50",
            request.RequestUri?.AbsoluteUri);
        Assert.Equal("application/vnd.github+json", request.Headers.Accept.ToString());
        Assert.Equal("ClaudeUsage/1.8.2", request.Headers.UserAgent.ToString());
        Assert.Equal(["Accept", "User-Agent"], request.Headers.Select(header => header.Key).Order());
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task AnythingButOkIsAnError(HttpStatusCode status)
    {
        using var feed = new GitHubReleaseFeed(
            "1.8.2",
            new StubHandler(_ => new HttpResponseMessage(status) { Content = new StringContent("[]") }));

        var failure = await Assert.ThrowsAsync<HttpRequestException>(
            () => feed.FetchAsync(CancellationToken.None));

        Assert.Equal(status, failure.StatusCode);
    }

    [Fact]
    public async Task AnUnknownAnswerIsAnError()
    {
        using var feed = new GitHubReleaseFeed("1.8.2", new StubHandler(_ => Json("{\"message\":\"no\"}")));

        await Assert.ThrowsAnyAsync<JsonException>(() => feed.FetchAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AnOversizedAnswerIsNotRead()
    {
        using var feed = new GitHubReleaseFeed(
            "1.8.2",
            new StubHandler(_ => Json("[" + new string(' ', GitHubReleaseFeed.MaximumResponseBytes) + "]")));

        await Assert.ThrowsAsync<HttpRequestException>(() => feed.FetchAsync(CancellationToken.None));
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json"),
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(answer(request));
        }
    }
}
