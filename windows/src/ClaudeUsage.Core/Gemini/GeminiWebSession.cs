using System.Collections.Frozen;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Gemini;

/// <summary>
/// The Google session cookies used for one account, and the approval they were read with. Only
/// the names Google needs are kept, in the order they arrived.
/// </summary>
public sealed record GeminiWebSession
{
    private const int MaximumHeaderBytes = 32_768;
    private const char LastPrintableAscii = '~';
    private const string HeaderPrefix = "cookie:";

    private static readonly string[] PrimaryCookieNames = ["SID", "__Secure-1PSID", "__Secure-3PSID"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <param name="cookie">A Cookie header, with or without its name.</param>
    /// <param name="accountIndex">Google account number from 0 to 9.</param>
    /// <param name="recoveryId">The <see cref="GeminiRecoverySource.Id"/> that may renew this session.</param>
    /// <param name="recoveryScope">That source's <see cref="GeminiRecoverySource.ScopeFingerprint"/>.</param>
    /// <exception cref="GeminiUsageException">The header has no usable session.</exception>
    [JsonConstructor]
    public GeminiWebSession(
        string cookie,
        int accountIndex,
        Guid? recoveryId = null,
        string? recoveryScope = null)
    {
        if (cookie is null
            || accountIndex is < 0 or > GeminiRecoverySource.MaximumAccountIndex
            || Encoding.UTF8.GetByteCount(cookie) > MaximumHeaderBytes
            || cookie.Any(character => character is < ' ' or '\u007f'))
        {
            throw InvalidCookie();
        }

        Cookie = Join(KeepAllowed(cookie));
        AccountIndex = accountIndex;
        RecoveryId = recoveryId;
        RecoveryScope = recoveryScope;
    }

    public static IReadOnlySet<string> AllowedCookieNames { get; } = new[]
    {
        "SID", "HSID", "SSID", "APISID", "SAPISID", "SIDCC",
        "__Secure-1PSID", "__Secure-3PSID", "__Secure-1PAPISID", "__Secure-3PAPISID",
        "__Secure-1PSIDTS", "__Secure-3PSIDTS", "__Secure-1PSIDCC", "__Secure-3PSIDCC",
    }.ToFrozenSet(StringComparer.Ordinal);

    public string Cookie { get; }

    public int AccountIndex { get; }

    [JsonPropertyName("recoveryID")]
    public Guid? RecoveryId { get; }

    public string? RecoveryScope { get; }

    /// <exception cref="JsonException">The text has another shape.</exception>
    /// <exception cref="GeminiUsageException">The stored cookies are not a session.</exception>
    public static GeminiWebSession FromJson(string json) =>
        JsonSerializer.Deserialize<GeminiWebSession>(json, JsonOptions)
        ?? throw new JsonException("The saved session is empty.");

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>The same cookies, no longer allowed to be renewed from a browser.</summary>
    public GeminiWebSession WithoutRecovery() => new(Cookie, AccountIndex);

    /// <summary>
    /// Applies the cookies Google rotated in a usage response. Anything that is not a successful
    /// answer from the usage host leaves the session as it is, and so does an unchanged value.
    /// </summary>
    /// <exception cref="GeminiUsageException">Google removed the last session cookie.</exception>
    public GeminiWebSession Renewed(
        int statusCode,
        Uri responseUri,
        IEnumerable<string> setCookieHeaders,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(responseUri);
        ArgumentNullException.ThrowIfNull(setCookieHeaders);
        if (statusCode != 200
            || responseUri.Scheme != Uri.UriSchemeHttps
            || responseUri.Host != GeminiProtocol.Host)
        {
            return this;
        }

        var pairs = KeepAllowed(Cookie);
        foreach (var header in setCookieHeaders)
        {
            if (GeminiSetCookie.Parse(header) is { } update
                && AllowedCookieNames.Contains(update.Name)
                && update.AppliesTo(responseUri))
            {
                Apply(pairs, update, now);
            }
        }

        return new GeminiWebSession(Join(pairs), AccountIndex, RecoveryId, RecoveryScope);
    }

    /// <summary>Leaves the cookies out, so a session can never reach a log by accident.</summary>
    public override string ToString() => $"{nameof(GeminiWebSession)} for account {AccountIndex}";

    private static void Apply(
        List<KeyValuePair<string, string>> pairs,
        GeminiSetCookie update,
        DateTimeOffset now)
    {
        var index = pairs.FindIndex(pair => pair.Key == update.Name);
        if (update.IsDeletedAt(now))
        {
            if (index >= 0)
            {
                pairs.RemoveAt(index);
            }

            return;
        }

        // Replacing in place keeps the order, so an unchanged answer never causes a write.
        var renewed = KeyValuePair.Create(update.Name, update.Value);
        if (index >= 0)
        {
            pairs[index] = renewed;
        }
        else
        {
            pairs.Add(renewed);
        }
    }

    private static List<KeyValuePair<string, string>> KeepAllowed(string header)
    {
        var input = header.Trim();
        if (input.StartsWith(HeaderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            input = input[HeaderPrefix.Length..];
        }

        var pairs = new List<KeyValuePair<string, string>>();
        foreach (var part in input.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0 || separator == part.Length - 1)
            {
                continue;
            }

            var name = part[..separator];
            if (AllowedCookieNames.Contains(name) && pairs.TrueForAll(pair => pair.Key != name))
            {
                pairs.Add(KeyValuePair.Create(name, part[(separator + 1)..]));
            }
        }

        return pairs;
    }

    private static string Join(List<KeyValuePair<string, string>> pairs)
    {
        var cookie = string.Join("; ", pairs.Select(pair => $"{pair.Key}={pair.Value}"));

        // HttpClient cannot send other characters in a header without changing them.
        return pairs.Exists(pair => PrimaryCookieNames.Contains(pair.Key))
            && cookie.All(character => character <= LastPrintableAscii)
                ? cookie
                : throw InvalidCookie();
    }

    private static GeminiUsageException InvalidCookie() => new(GeminiUsageError.InvalidCookie);
}
