namespace ClaudeUsage.Core.History;

/// <summary>Where Claude Code and Codex keep their logs, including a moved configuration folder.</summary>
public static class LocalUsagePaths
{
    /// <param name="readVariable">Returns an environment variable, or null when it is not set.</param>
    /// <param name="home">The user's profile folder.</param>
    public static string ClaudeProjects(Func<string, string?> readVariable, string home) =>
        Path.Combine(ToolFolder(readVariable, "CLAUDE_CONFIG_DIR", home, ".claude"), "projects");

    /// <inheritdoc cref="ClaudeProjects(Func{string, string?}, string)"/>
    public static string CodexHome(Func<string, string?> readVariable, string home) =>
        ToolFolder(readVariable, "CODEX_HOME", home, ".codex");

    public static string ClaudeProjects() =>
        ClaudeProjects(Environment.GetEnvironmentVariable, UserProfile);

    public static string CodexHome() =>
        CodexHome(Environment.GetEnvironmentVariable, UserProfile);

    private static string UserProfile =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string ToolFolder(
        Func<string, string?> readVariable,
        string variable,
        string home,
        string defaultName)
    {
        ArgumentNullException.ThrowIfNull(readVariable);
        var configured = readVariable(variable);
        return string.IsNullOrWhiteSpace(configured) ? Path.Combine(home, defaultName) : configured;
    }
}
