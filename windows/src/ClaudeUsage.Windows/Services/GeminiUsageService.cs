using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Sends the usage query. It keeps no cookies of its own and never follows a redirect, so the
/// session only ever goes to Gemini.
/// </summary>
public sealed class GeminiUsageService : IGeminiUsageClient, IDisposable
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    private const int MaximumResponseBytes = 1024 * 1024;

    private static readonly ProductInfoHeaderValue UserAgent = new(
        "ClaudeUsage-Windows",
        typeof(GeminiUsageService).Assembly.GetName().Version?.ToString(3) ?? "0");

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _time;

    public GeminiUsageService(HttpMessageHandler? handler = null, TimeProvider? time = null)
    {
        _httpClient = new HttpClient(handler ?? CreateHandler(), disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        _time = time ?? TimeProvider.System;
    }

    public async Task<GeminiUsageFetch> FetchAsync(
        GeminiWebSession session,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        using var timeout = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeout.Token);
        try
        {
            return await SendAsync(session, linked.Token).ConfigureAwait(false);
        }
        catch (GeminiUsageException)
        {
            throw;
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Nothing from the exchange goes into the message: it may be shown or logged.
            throw new GeminiUsageException(GeminiUsageError.Network, exception);
        }
    }

    public void Dispose() => _httpClient.Dispose();

    internal static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    };

    private async Task<GeminiUsageFetch> SendAsync(
        GeminiWebSession session,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(session);
        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        if (FailureOf((int)response.StatusCode) is { } failure)
        {
            throw new GeminiUsageException(failure);
        }

        var body = await ReadBodyAsync(response.Content, cancellationToken).ConfigureAwait(false);
        var usage = GeminiUsageDecoder.Decode(body.Span);
        cancellationToken.ThrowIfCancellationRequested();

        // Renewed cookies count only when they come with a real reading.
        var renewed = session.Renewed(
            (int)response.StatusCode,
            response.RequestMessage?.RequestUri ?? request.RequestUri!,
            response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            _time.GetUtcNow());
        return new GeminiUsageFetch(usage, renewed);
    }

    private static HttpRequestMessage CreateRequest(GeminiWebSession session)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            GeminiProtocol.RequestUri(session.AccountIndex))
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Referrer = GeminiProtocol.UsagePageUri;
        request.Headers.UserAgent.Add(UserAgent);
        request.Headers.TryAddWithoutValidation("Cookie", session.Cookie);
        if (session.AccountIndex > 0)
        {
            request.Headers.Add(GeminiProtocol.AccountHeader, $"{session.AccountIndex}");
        }

        return request;
    }

    private static GeminiUsageError? FailureOf(int statusCode) => statusCode switch
    {
        200 => null,
        401 => GeminiUsageError.AuthExpired,
        (>= 301 and <= 399) or 403 => GeminiUsageError.RequestRejected,
        429 => GeminiUsageError.RateLimited,
        _ => GeminiUsageError.Network,
    };

    private static async Task<ReadOnlyMemory<byte>> ReadBodyAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var body = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int count;
        while ((count = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            // Counted after decompression, so a small packed answer cannot fill the memory.
            if (body.Length + count > MaximumResponseBytes)
            {
                throw new GeminiUsageException(GeminiUsageError.ResponseChanged);
            }

            body.Write(buffer, 0, count);
        }

        return body.GetBuffer().AsMemory(0, (int)body.Length);
    }
}
