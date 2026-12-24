using System.ComponentModel;
using System.Diagnostics;

namespace ClaudeUsage.Windows.Composition;

/// <summary>Opens pages in the default browser.</summary>
internal static class WebPages
{
    public static readonly Uri CodexUsage = new("https://chatgpt.com/codex/cloud/settings/analytics#usage");

    /// <returns>False when Windows could not open a browser.</returns>
    /// <exception cref="ArgumentException">
    /// The address is not https. The shell would start any program for other addresses.
    /// </exception>
    public static bool TryOpen(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (!address.IsAbsoluteUri || address.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Only https addresses can be opened.", nameof(address));
        }

        try
        {
            using var browser = Process.Start(new ProcessStartInfo(address.AbsoluteUri)
            {
                UseShellExecute = true,
            });
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }
}
