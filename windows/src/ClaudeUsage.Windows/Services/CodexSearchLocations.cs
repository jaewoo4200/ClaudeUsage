using System.Runtime.InteropServices;

namespace ClaudeUsage.Windows.Services;

/// <summary>The parts of this PC <see cref="CodexExecutableLocator"/> looks at.</summary>
/// <param name="LocalAppData">The user's local application data folder.</param>
/// <param name="RoamingAppData">The user's roaming application data folder.</param>
/// <param name="UserProfile">The user's home folder.</param>
/// <param name="ProgramFiles">The folder that holds <c>WindowsApps</c>.</param>
/// <param name="SearchPath">The value of <c>PATH</c>.</param>
/// <param name="IsArm64">True on an ARM64 edition of Windows.</param>
/// <param name="PackagePath">Finds the install folder of the desktop app, or null.</param>
internal sealed record CodexSearchLocations(
    string LocalAppData,
    string RoamingAppData,
    string UserProfile,
    string ProgramFiles,
    string? SearchPath,
    bool IsArm64,
    Func<string?> PackagePath)
{
    public static CodexSearchLocations Current() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetEnvironmentVariable("PATH"),
        RuntimeInformation.OSArchitecture == Architecture.Arm64,
        CodexDesktopPackage.FindInstallPath);
}
