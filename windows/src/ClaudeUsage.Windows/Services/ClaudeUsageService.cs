using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Windows.Services;

/// <summary>Reads the plan and the usage limits of a Claude account from claude.ai.</summary>
public sealed class ClaudeUsageService : IClaudeUsageSource
{
    public const string DefaultUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
        + "AppleWebKit/537.36 (KHTML, like Gecko) "
        + "Chrome/140.0.0.0 Safari/537.36 Edg/140.0.0.0";

    /// <summary>For one request, from connecting to the end of the body.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    private const int MaximumResponseBytes = 2 * 1024 * 1024;
    private const int MaximumRedirects = 5;
    private static readonly Uri BaseUri = new("https://claude.ai/");

    private readonly HttpClient _httpClient;
    private readonly IClaudeCookieStore _cookieStore;
    private readonly string _userAgent;
    private readonly TimeProvider _time;

    /// <param name="httpClient">
    /// Must not follow redirects or keep cookies itself: this service sends the session and
    /// decides where it may go.
    /// </param>
    /// <param name="cookieStore">Holds the saved session.</param>
    /// <param name="userAgent">Defaults to <see cref="DefaultUserAgent"/>.</param>
    /// <param name="time">Clock for the timeout.</param>
    public ClaudeUsageService(
        HttpClient httpClient,
        IClaudeCookieStore cookieStore,
        string? userAgent = null,
        TimeProvider? time = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _cookieStore = cookieStore ?? throw new ArgumentNullException(nameof(cookieStore));
        _time = time ?? TimeProvider.System;
        _userAgent = string.IsNullOrWhiteSpace(userAgent) ? DefaultUserAgent : userAgent.Trim();
        if (_userAgent.Contains('\r') || _userAgent.Contains('\n'))
        {
            throw new ArgumentException("The user agent contains an invalid line break.", nameof(userAgent));
        }
    }

    public async Task<bool> HasSessionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(await _cookieStore.LoadAsync(cancellationToken));
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            return false;
        }
    }

    /// <summary>
    /// Reads the usage with the saved session. A session claude.ai refuses is removed, unless a
    /// newer one was saved in the meantime.
    /// </summary>
    public async Task<ClaudeAccountSnapshot> FetchSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var cookieHeader = await LoadSessionAsync(cancellationToken);
        try
        {
            return await FetchSnapshotAsync(cookieHeader, cancellationToken);
        }
        catch (ClaudeUsageException exception)
            when (exception.Kind == ClaudeUsageErrorKind.AuthenticationExpired)
        {
            await ClearExpiredSessionAsync(cookieHeader);
            throw;
        }
    }

    /// <summary>
    /// Checks a session that is not saved yet by reading the usage with it. Never reads, writes
    /// or clears the saved one.
    /// </summary>
    /// <exception cref="ClaudeUsageException">Every failure except cancellation.</exception>
    public async Task<ClaudeAccountSnapshot> FetchSnapshotAsync(
        string candidateCookieHeader,
        CancellationToken cancellationToken)
    {
        if (!IsSendable(candidateCookieHeader))
        {
            throw new ClaudeUsageException(ClaudeUsageErrorKind.NoCookie, "The Claude session is invalid.");
        }

        var organizations = await GetAsync("api/organizations", candidateCookieHeader, cancellationToken);
        var organization = Decode(() => ClaudeOrganizationParser.Select(organizations, candidateCookieHeader));
        var usage = await GetAsync(
            $"api/organizations/{Uri.EscapeDataString(organization.Id)}/usage",
            candidateCookieHeader,
            cancellationToken);
        return new ClaudeAccountSnapshot(organization, Decode(() => ClaudeUsageParser.Parse(usage)));
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) =>
        _cookieStore.ClearAsync(cancellationToken);

    private async Task<string> LoadSessionAsync(CancellationToken cancellationToken)
    {
        string? cookieHeader;
        try
        {
            cookieHeader = await _cookieStore.LoadAsync(cancellationToken);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            throw new ClaudeUsageException(
                ClaudeUsageErrorKind.NoCookie,
                "The saved Claude session could not be read.",
                exception);
        }

        return string.IsNullOrWhiteSpace(cookieHeader)
            ? throw new ClaudeUsageException(ClaudeUsageErrorKind.NoCookie, "There is no Claude session.")
            : cookieHeader;
    }

    private async Task ClearExpiredSessionAsync(string cookieHeader)
    {
        try
        {
            _ = await _cookieStore.ClearIfMatchesAsync(cookieHeader, CancellationToken.None);
        }
        catch (Exception exception) when (IsStoreFailure(exception))
        {
            // The caller still has to learn that the session expired. A file that cannot be
            // deleted is refused again next time, and the next sign-in replaces it.
        }
    }

    private static T Decode<T>(Func<T> parse)
    {
        try
        {
            return parse();
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new ClaudeUsageException(
                ClaudeUsageErrorKind.InvalidResponse,
                "Claude returned an unsupported response.",
                exception);
        }
    }

    private async Task<string> GetAsync(
        string path,
        string cookieHeader,
        CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(RequestTimeout, _time);
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            using var response = await SendAsync(new Uri(BaseUri, path), cookieHeader, request.Token);
            return response.IsSuccessStatusCode
                ? await ReadBodyAsync(response.Content, request.Token)
                : throw ClaudeUsageException.FromStatus(response.StatusCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw ClaudeUsageException.TimedOut();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw ClaudeUsageException.FromTransport(exception);
        }
    }

    /// <summary>Follows a few redirects inside claude.ai. Any other one is returned as it is.</summary>
    private async Task<HttpResponseMessage> SendAsync(
        Uri uri,
        string cookieHeader,
        CancellationToken cancellationToken)
    {
        for (var redirects = 0; ; redirects++)
        {
            using var request = CreateRequest(uri, cookieHeader);
            var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (redirects == MaximumRedirects
                || !IsRedirect(response.StatusCode)
                || !Uri.TryCreate(uri, response.Headers.Location, out var target)
                || !ClaudeRedirectPolicy.Permits(target))
            {
                return response;
            }

            response.Dispose();
            uri = target;
        }
    }

    private HttpRequestMessage CreateRequest(Uri uri, string cookieHeader)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
        request.Headers.Referrer = BaseUri;
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        return request;
    }

    private static async Task<string> ReadBodyAsync(HttpContent content, CancellationToken cancellationToken)
    {
        try
        {
            await content.LoadIntoBufferAsync(MaximumResponseBytes, cancellationToken);
        }
        catch (HttpRequestException exception)
            when (exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new ClaudeUsageException(
                ClaudeUsageErrorKind.InvalidResponse,
                "The Claude response was unexpectedly large.",
                exception);
        }

        using var reader = new StreamReader(await content.ReadAsStreamAsync(cancellationToken), Encoding.UTF8);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static bool IsRedirect(HttpStatusCode statusCode) => statusCode
        is HttpStatusCode.MovedPermanently
        or HttpStatusCode.Found
        or HttpStatusCode.SeeOther
        or HttpStatusCode.TemporaryRedirect
        or HttpStatusCode.PermanentRedirect;

    /// <summary>A header holds visible ASCII only. A line break could add another header.</summary>
    private static bool IsSendable(string? cookieHeader) =>
        !string.IsNullOrWhiteSpace(cookieHeader)
        && cookieHeader.All(character => character is >= ' ' and <= '~');

    /// <summary>What <see cref="IClaudeCookieStore"/> throws for a missing right or a damaged file.</summary>
    private static bool IsStoreFailure(Exception exception) => exception
        is CryptographicException
        or IOException
        or UnauthorizedAccessException
        or SecurityException
        or ArgumentException;
}
