namespace ClaudeUsage.Windows.Services;

/// <summary>The Codex desktop app as installed from the Microsoft Store.</summary>
internal static class CodexDesktopPackage
{
    private const string FamilyName = "OpenAI.Codex_2p2nqsd0c76g0";

    /// <inheritdoc cref="DesktopAppPackage.FindInstallPath"/>
    public static string? FindInstallPath() => DesktopAppPackage.FindInstallPath(FamilyName);
}
