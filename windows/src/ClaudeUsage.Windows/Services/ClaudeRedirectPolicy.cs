namespace ClaudeUsage.Windows.Services;

/// <summary>A request that carries the session may only be redirected within claude.ai.</summary>
internal static class ClaudeRedirectPolicy
{
    public static bool Permits(Uri? target) =>
        target is { IsAbsoluteUri: true, Host: "claude.ai", IsDefaultPort: true, UserInfo: "" }
        && target.Scheme == Uri.UriSchemeHttps;
}
