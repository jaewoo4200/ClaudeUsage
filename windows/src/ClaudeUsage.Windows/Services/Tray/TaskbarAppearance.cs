using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace ClaudeUsage.Windows.Services.Tray;

/// <summary>What a tray icon has to match: the colours of the taskbar and the size of its icons.</summary>
/// <param name="IsLight">Whether the taskbar is light. It has its own setting, apart from apps.</param>
/// <param name="ContrastColor">The text colour of a high contrast theme, or null without one.</param>
/// <param name="IconSize">Width and height of an icon in pixels, for example 16 at 100%.</param>
internal sealed partial record TaskbarAppearance(bool IsLight, Color? ContrastColor, int IconSize)
{
    private const string PersonalizationKey =
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private const string LightTaskbarValue = "SystemUsesLightTheme";
    private const int SmallIconWidth = 49;
    private const int SmallestIcon = 16;

    public static TaskbarAppearance Read() => new(
        ReadIsLight(),
        Forms.SystemInformation.HighContrast ? Color.FromArgb(SystemColors.WindowText.ToArgb()) : null,
        ReadIconSize());

    private static bool ReadIsLight()
    {
        try
        {
            // The value is missing before Windows 10 1903, where the taskbar is always dark.
            return Registry.GetValue(PersonalizationKey, LightTaskbarValue, 0) is int and not 0;
        }
        catch (Exception exception) when (exception is IOException or SecurityException)
        {
            // White numbers are readable on the dark taskbar that Windows has by default.
            return false;
        }
    }

    private static int ReadIconSize()
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        var dpi = taskbar == 0 ? 0 : GetDpiForWindow(taskbar);
        var size = GetSystemMetricsForDpi(SmallIconWidth, dpi == 0 ? GetDpiForSystem() : dpi);
        return Math.Max(SmallestIcon, size);
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? title);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForSystem();

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int index, uint dpi);
}
