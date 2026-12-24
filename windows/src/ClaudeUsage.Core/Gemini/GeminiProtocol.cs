namespace ClaudeUsage.Core.Gemini;

/// <summary>
/// The single read-only query the Gemini usage page sends for its subscription limits. It has no
/// body and no page token: the session cookies are the only credential.
/// </summary>
public static class GeminiProtocol
{
    public const string Host = "gemini.google.com";
    public const string AccountHeader = "X-Goog-AuthUser";

    private const string QuerySignature = "2/dWbCvkVB0X16r9NPnxifeOAAqdCqMf0xeWvau9yPy7g=";

    private const string Variables =
        """{"g1Request":{"entrypoints":["GEMINI_USAGE_SETTINGS_UPGRADE_BANNER"]},"workspaceRequest":{"recommendationsForSurfaceRequests":[]}}""";

    public static Uri UsagePageUri { get; } = new($"https://{Host}/usage");

    /// <summary>The query address without parameters. Cookie paths are matched against it.</summary>
    public static Uri QueryUri { get; } =
        new($"https://{Host}/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery");

    /// <summary>
    /// The first account is addressed by leaving <c>authuser</c> out: Google answers a query
    /// that says <c>authuser=0</c> with a redirect.
    /// </summary>
    public static Uri RequestUri(int accountIndex)
    {
        var query = $"query_signature={Escape(QuerySignature)}&variables={Escape(Variables)}";
        return new Uri(accountIndex > 0
            ? $"{QueryUri}?{query}&authuser={accountIndex}"
            : $"{QueryUri}?{query}");
    }

    // The macOS app leaves these three characters as they are, so both send the same address.
    private static string Escape(string value) => Uri.EscapeDataString(value)
        .Replace("%2F", "/", StringComparison.Ordinal)
        .Replace("%3A", ":", StringComparison.Ordinal)
        .Replace("%2C", ",", StringComparison.Ordinal);
}
