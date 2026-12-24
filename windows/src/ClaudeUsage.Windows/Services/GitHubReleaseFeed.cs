using System.Net;
using System.Net.Http;
using ClaudeUsage.Core.Updates;

namespace ClaudeUsage.Windows.Services;

/// <summary>Where the update checker learns about published releases.</summary>
public interface IReleaseFeed
{
    /// <exception cref="HttpRequestException">No connection, or an answer other than 200.</exception>
    /// <exception cref="System.Text.Json.JsonException">The answer is not a release list.</exception>
    /// <exception cref="OperationCanceledException">Cancelled, or no answer in time.</exception>
    Task<IReadOnlyList<PublishedRelease>> FetchAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Reads the public release list of the project. It has its own client, so no Claude cookie or
/// session can ever be sent along.
/// </summary>
public sealed class GitHubReleaseFeed : IReleaseFeed, IDisposable
{
    public static readonly Uri Endpoint =
        new("https://api.github.com/repos/jaewoo4200/ClaudeUsage/releases?per_page=50");

    internal const int MaximumResponseBytes = 4 * 1024 * 1024;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _client;
    private readonly string _userAgent;

    public GitHubReleaseFeed(string? appVersion = null)
        : this(
            appVersion ?? AppVersion.Current,
            new SocketsHttpHandler
            {
                UseCookies = false,
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All,
            })
    {
    }

    internal GitHubReleaseFeed(string appVersion, HttpMessageHandler handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appVersion);
        _userAgent = $"ClaudeUsage/{appVersion}";
        _client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = RequestTimeout,
            MaxResponseContentBufferSize = MaximumResponseBytes,
        };
    }

    public async Task<IReadOnlyList<PublishedRelease>> FetchAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        using var response = await _client.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new HttpRequestException(
                "The release list could not be read.",
                inner: null,
                response.StatusCode);
        }

        return PublishedRelease.ParseList(await response.Content.ReadAsByteArrayAsync(cancellationToken));
    }

    public void Dispose() => _client.Dispose();
}
