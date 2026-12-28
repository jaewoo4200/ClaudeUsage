using System.Diagnostics;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Services;

/// <summary>Makes the app known to Windows as a sender of notifications.</summary>
internal interface IToastAppRegistration
{
    /// <summary>Does nothing after the first success in this process.</summary>
    /// <exception cref="Exception">Windows refused the registration.</exception>
    void EnsureRegistered();
}

/// <summary>Writes one AppUserModelId entry for the current user.</summary>
internal interface IAppUserModelIdStore
{
    void Write(string appUserModelId, string displayName, string? iconPath);
}

/// <summary>
/// The portable ZIP has no package identity, so Windows needs a registered AppUserModelId before
/// it shows a toast. An MSIX build has its own identity and must not use this.
/// </summary>
internal sealed class PortableToastAppRegistration(
    IAppUserModelIdStore store,
    string iconPath,
    Func<byte[]> readIconPng) : IToastAppRegistration
{
    public const string AppUserModelId = "ClaudeUsage.Windows";
    private const string DisplayName = "ClaudeUsage";

    private bool _isRegistered;

    public void EnsureRegistered()
    {
        if (_isRegistered)
        {
            return;
        }

        store.Write(AppUserModelId, DisplayName, SaveIcon());
        _isRegistered = true;
    }

    /// <summary>The icon is copied because the extracted ZIP folder can move or disappear.</summary>
    /// <returns>Null when there is no icon file. Toasts then show without one.</returns>
    private string? SaveIcon()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(iconPath)!);
            File.WriteAllBytes(iconPath, readIconPng());
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            Debug.WriteLine($"Notification icon could not be saved: {exception.GetType().Name}");
        }

        return File.Exists(iconPath) ? iconPath : null;
    }
}

/// <summary><c>HKCU\Software\Classes\AppUserModelId</c>. No administrator rights are needed.</summary>
internal sealed class CurrentUserAppUserModelIdStore : IAppUserModelIdStore
{
    private const string RootPath = @"Software\Classes\AppUserModelId\";

    public void Write(string appUserModelId, string displayName, string? iconPath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RootPath + appUserModelId, writable: true);
        key.SetValue("DisplayName", displayName, RegistryValueKind.String);
        if (iconPath is not null)
        {
            key.SetValue("IconUri", iconPath, RegistryValueKind.String);
        }
    }
}
