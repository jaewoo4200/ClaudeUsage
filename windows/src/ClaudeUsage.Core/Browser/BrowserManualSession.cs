using System.Text;

namespace ClaudeUsage.Core.Browser;

/// <summary>Checks a session the user typed or pasted, and keeps only what the service needs.</summary>
public static class BrowserManualSession
{
    private const string ClaudeName = "sessionKey=";
    private const string ClaudeValuePrefix = "sk-ant-sid";
    private const int MinimumClaudeLength = 30;
    private const int MaximumClaudeLength = 4096;
    private const string GeminiHeaderPrefix = "cookie:";
    private const int MaximumGeminiBytes = 32_768;

    private static readonly string[] GeminiPrimaryNames = ["SID", "__Secure-1PSID", "__Secure-3PSID"];

    /// <returns>A Cookie header, or null when the input is not a usable session.</returns>
    public static string? ToCookieHeader(BrowserSessionProvider provider, string input) => provider switch
    {
        BrowserSessionProvider.Claude => ToClaudeHeader(input),
        BrowserSessionProvider.Gemini => ToGeminiHeader(input),
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>Accepts one sessionKey value, never a cURL command or a whole Cookie header.</summary>
    private static string? ToClaudeHeader(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var value = input.Trim();
        if (value.StartsWith(ClaudeName, StringComparison.Ordinal))
        {
            value = value[ClaudeName.Length..];
        }

        var isValid = value.Length is >= MinimumClaudeLength and <= MaximumClaudeLength
            && value.StartsWith(ClaudeValuePrefix, StringComparison.Ordinal)
            && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
        return isValid ? ClaudeName + value : null;
    }

    /// <summary>
    /// Accepts a Cookie header with a Google session. Text outside printable ASCII is refused
    /// before trimming, because it cannot be sent in a header unchanged.
    /// </summary>
    private static string? ToGeminiHeader(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (Encoding.UTF8.GetByteCount(input) > MaximumGeminiBytes
            || input.Any(character => character is < ' ' or > '~'))
        {
            return null;
        }

        var text = input.Trim();
        if (text.StartsWith(GeminiHeaderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[GeminiHeaderPrefix.Length..];
        }

        var allowedNames = BrowserSessionScope.For(BrowserSessionProvider.Gemini).CookieNames;
        var pairs = text
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2 && pair[1].Length > 0 && allowedNames.Contains(pair[0]))
            .DistinctBy(pair => pair[0], StringComparer.Ordinal)
            .ToArray();
        return pairs.Any(pair => GeminiPrimaryNames.Contains(pair[0], StringComparer.Ordinal))
            ? string.Join("; ", pairs.Select(pair => $"{pair[0]}={pair[1]}"))
            : null;
    }
}
