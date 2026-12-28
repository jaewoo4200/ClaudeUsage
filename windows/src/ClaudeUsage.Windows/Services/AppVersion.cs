using System.Reflection;

namespace ClaudeUsage.Windows.Services;

/// <summary>The version from <c>Directory.Build.props</c>, without the source revision.</summary>
internal static class AppVersion
{
    public static string Current { get; } = typeof(AppVersion).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
        .InformationalVersion.Split('+')[0]
        ?? "0.0.0";
}
