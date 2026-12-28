using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using PackageManager = global::Windows.Management.Deployment.PackageManager;

namespace ClaudeUsage.Windows.Services;

/// <summary>A desktop app that Windows installed as a package.</summary>
internal static class DesktopAppPackage
{
    /// <summary>
    /// The folder of the newest installed version for the current user, or null. The path contains
    /// the version, and a normal user cannot list the folder above it.
    /// </summary>
    public static string? FindInstallPath(string familyName)
    {
        try
        {
            return new PackageManager()
                .FindPackagesForUser(userSecurityId: string.Empty, familyName)
                .OrderByDescending(package => package.InstalledDate)
                .Select(package => package.InstalledPath)
                .FirstOrDefault(path => !string.IsNullOrEmpty(path));
        }
        catch (Exception exception) when (
            exception is COMException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            Debug.WriteLine($"Package lookup failed for {familyName}: {exception.GetType().Name}");
            return null;
        }
    }
}
