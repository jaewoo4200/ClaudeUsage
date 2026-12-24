using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ClaudeUsage.Windows.Design;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Lets the title bar that Windows draws follow the appearance chosen in the app, as it does on
/// macOS. Without it the title bar stays light above a dark page.
/// </summary>
internal static class WindowCaption
{
    private const int UseImmersiveDarkMode = 20;

    private static readonly DependencyProperty TokensProperty = DependencyProperty.RegisterAttached(
        "Tokens",
        typeof(DesignTokens),
        typeof(WindowCaption),
        new PropertyMetadata(null, static (sender, _) => Apply((Window)sender)));

    /// <summary>Call it once in the constructor of a window with a title bar.</summary>
    public static void FollowAppTheme(Window window)
    {
        window.SourceInitialized += static (sender, _) => Apply((Window)sender!);
        window.SetResourceReference(TokensProperty, DesignTokens.ResourceKey);
    }

    private static void Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0 || window.GetValue(TokensProperty) is not DesignTokens tokens)
        {
            return;
        }

        // A contrast theme has its own title bar colours.
        var isDark = tokens is { IsDark: true, IsHighContrast: false } ? 1 : 0;

        // A Windows version without this attribute refuses it and keeps the light title bar.
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref isDark, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
