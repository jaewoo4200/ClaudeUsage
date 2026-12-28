using System.Globalization;

namespace ClaudeUsage.Core.Gemini;

/// <summary>One <c>Set-Cookie</c> header, read by the browser rules of RFC 6265.</summary>
internal sealed record GeminiSetCookie(
    string Name,
    string Value,
    bool IsSecure,
    string? Domain,
    string? Path,
    DateTimeOffset? Expires,
    long? MaxAgeSeconds)
{
    private const string AllGoogleDomain = "google.com";

    // The weekday is dropped first, because it is redundant and sometimes wrong.
    private static readonly string[] ExpiryFormats =
    [
        "d MMM yyyy HH:mm:ss 'GMT'",
        "d-MMM-yyyy HH:mm:ss 'GMT'",
        "d-MMM-yy HH:mm:ss 'GMT'",
    ];

    public static GeminiSetCookie? Parse(string header)
    {
        var parts = header.Split(';', StringSplitOptions.TrimEntries);
        var (name, value) = SplitPair(parts[0]);
        if (name.Length == 0 || value is null)
        {
            return null;
        }

        var attributes = parts.Skip(1).Select(SplitPair).ToArray();
        return new GeminiSetCookie(
            name,
            value,
            attributes.Any(attribute => IsNamed(attribute, "Secure")),
            Last(attributes, "Domain"),
            Last(attributes, "Path"),
            ParseExpiry(Last(attributes, "Expires")),
            long.TryParse(
                Last(attributes, "Max-Age"),
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var seconds)
                ? seconds
                : null);
    }

    /// <summary>Max-Age decides when both are present.</summary>
    public bool IsDeletedAt(DateTimeOffset now) =>
        Value.Length == 0 || (MaxAgeSeconds is { } seconds ? seconds <= 0 : Expires <= now);

    /// <summary>Secure, for Google or the usage host only, and valid for the requested path.</summary>
    public bool AppliesTo(Uri request) =>
        IsSecure && IsGoogleDomain(request.Host) && MatchesPath(request.AbsolutePath);

    private bool IsGoogleDomain(string requestHost)
    {
        var domain = (Domain ?? requestHost).Trim('.').ToLowerInvariant();
        return domain is AllGoogleDomain or GeminiProtocol.Host;
    }

    private bool MatchesPath(string requestPath)
    {
        // Without a usable path the cookie belongs to the folder of the request itself.
        if (Path is not { } path || !path.StartsWith('/'))
        {
            return true;
        }

        return requestPath.StartsWith(path, StringComparison.Ordinal)
            && (requestPath.Length == path.Length
                || path.EndsWith('/')
                || requestPath[path.Length] == '/');
    }

    private static DateTimeOffset? ParseExpiry(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var date = text[(text.IndexOf(',') + 1)..].Trim();
        return DateTimeOffset.TryParseExact(
            date,
            ExpiryFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var expires)
            ? expires
            : null;
    }

    private static string? Last((string Name, string? Value)[] attributes, string name) =>
        attributes.LastOrDefault(attribute => IsNamed(attribute, name)).Value is { Length: > 0 } value
            ? value
            : null;

    private static bool IsNamed((string Name, string? Value) attribute, string name) =>
        name.Equals(attribute.Name, StringComparison.OrdinalIgnoreCase);

    private static (string Name, string? Value) SplitPair(string text)
    {
        var separator = text.IndexOf('=');
        return separator < 0
            ? (text, null)
            : (text[..separator].TrimEnd(), text[(separator + 1)..].TrimStart());
    }
}
