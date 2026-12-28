using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using ClaudeUsage.Core.Browser;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Services;

/// <summary>Opens a page in one Firefox profile, so the user signs in where the app will read.</summary>
/// <param name="findExecutable">Returns null when Firefox is not installed.</param>
/// <param name="start">Returns false when Windows did not start the program.</param>
internal sealed class FirefoxLauncher(Func<string?> findExecutable, Func<ProcessStartInfo, bool> start)
{
    private const string ExecutableName = "firefox.exe";
    private const string AppPathKey =
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + ExecutableName;

    internal FirefoxLauncher()
        : this(FindExecutable, StartProcess)
    {
    }

    /// <param name="profileName">Null opens the profile Firefox starts with.</param>
    /// <exception cref="BrowserSessionException">Firefox is not installed or did not start.</exception>
    internal void Open(string? profileName, Uri page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var executable = findExecutable()
            ?? throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
        try
        {
            if (!start(CreateStartInfo(executable, profileName, page)))
            {
                throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
            }
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or InvalidOperationException)
        {
            throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable, exception);
        }
    }

    internal static ProcessStartInfo CreateStartInfo(string executable, string? profileName, Uri page)
    {
        // Separate arguments keep a profile name from being read as another option.
        var information = new ProcessStartInfo(executable) { UseShellExecute = false };
        if (profileName is not null)
        {
            information.ArgumentList.Add("-P");
            information.ArgumentList.Add(profileName);
        }

        information.ArgumentList.Add(page.AbsoluteUri);
        return information;
    }

    private static bool StartProcess(ProcessStartInfo information)
    {
        using var process = Process.Start(information);
        return process is not null;
    }

    private static string? FindExecutable() =>
        new[] { Registry.LocalMachine, Registry.CurrentUser }
            .Select(ReadAppPath)
            .FirstOrDefault(path =>
                FirefoxProfileList.IsLocalAbsolutePath(path)
                && string.Equals(Path.GetFileName(path), ExecutableName, StringComparison.OrdinalIgnoreCase)
                && File.Exists(path));

    private static string? ReadAppPath(RegistryKey hive)
    {
        try
        {
            using var key = hive.OpenSubKey(AppPathKey);
            return (key?.GetValue(null) as string)?.Trim().Trim('"');
        }
        catch (Exception exception) when (
            exception is SecurityException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
