using System.Diagnostics.CodeAnalysis;

namespace ClaudeUsage.Windows.Services;

internal static class WebAddressPolicy
{
    /// <summary>Accepts https on its default port and without a user name inside the address.</summary>
    internal static bool TryGetSecureHost(string? rawUri, [NotNullWhen(true)] out string? host)
    {
        if (Uri.TryCreate(rawUri, UriKind.Absolute, out var uri)
            && uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && uri.IsDefaultPort
            && string.IsNullOrEmpty(uri.UserInfo))
        {
            host = uri.IdnHost;
            return true;
        }

        host = null;
        return false;
    }

    /// <summary>Compares whole labels, so <c>notokta.com</c> is not in <c>okta.com</c>.</summary>
    internal static bool IsHostOrSubdomain(string host, string zone) =>
        host.Equals(zone, StringComparison.OrdinalIgnoreCase)
        || host.EndsWith($".{zone}", StringComparison.OrdinalIgnoreCase);
}
