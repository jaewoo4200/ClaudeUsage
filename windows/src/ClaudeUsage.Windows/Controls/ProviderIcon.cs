using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using Microsoft.Win32;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;
using MediaLinearGradientBrush = System.Windows.Media.LinearGradientBrush;
using MediaPen = System.Windows.Media.Pen;
using MediaPenLineCap = System.Windows.Media.PenLineCap;
using MediaPenLineJoin = System.Windows.Media.PenLineJoin;
using MediaSolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

public enum ProviderBrand
{
    Claude,
    Codex,
    Gemini,
}

/// <summary>
/// Displays the installed desktop application's icon when Windows can resolve it.
/// A vector Claude/Codex mark is always available, so missing or protected package
/// paths never leave a letter tile or a broken image behind. Gemini has no desktop
/// application, so its mark is bundled (see Resources/GeminiCredits.txt).
/// </summary>
public sealed class ProviderIcon : FrameworkElement
{
    public static readonly DependencyProperty ProviderProperty = DependencyProperty.Register(
        nameof(Provider),
        typeof(ProviderBrand),
        typeof(ProviderIcon),
        new FrameworkPropertyMetadata(ProviderBrand.Claude, OnProviderChanged));

    private ImageSource? _installedIcon;

    public ProviderIcon()
    {
        Focusable = false;
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Loaded += OnLoaded;
    }

    public static ProviderBrand BrandOf(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => ProviderBrand.Claude,
        UsageProvider.Codex => ProviderBrand.Codex,
        UsageProvider.Gemini => ProviderBrand.Gemini,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    public ProviderBrand Provider
    {
        get => (ProviderBrand)GetValue(ProviderProperty);
        set => SetValue(ProviderProperty, value);
    }

    protected override WpfSize MeasureOverride(WpfSize availableSize)
    {
        var width = double.IsNaN(Width) ? 36 : Width;
        var height = double.IsNaN(Height) ? 36 : Height;
        return new WpfSize(width, height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0)
        {
            return;
        }

        var bounds = new WpfRect(
            (ActualWidth - size) / 2,
            (ActualHeight - size) / 2,
            size,
            size);
        if (Provider == ProviderBrand.Gemini)
        {
            drawingContext.DrawImage(GeminiMark.Value, bounds);
            return;
        }

        var edge = ClearEdgeOf(size);
        bounds.Inflate(-edge, -edge);
        if (_installedIcon is not null)
        {
            drawingContext.DrawImage(_installedIcon, bounds);
            return;
        }

        if (Provider == ProviderBrand.Claude)
        {
            DrawClaudeFallback(drawingContext, bounds);
        }
        else
        {
            DrawCodexFallback(drawingContext, bounds);
        }
    }

    /// <summary>
    /// The clear edge of an application icon on macOS, which Windows icons do not have. Measured in
    /// the macOS pictures: it is no fixed share, because each size has its own drawing of the icon.
    /// </summary>
    private static double ClearEdgeOf(double size) => size switch
    {
        20 => 1.5,
        28 => 2.5,
        _ => size / 18,
    };

    private async void OnLoaded(object sender, RoutedEventArgs e) => await LoadInstalledIconAsync();

    private async Task LoadInstalledIconAsync()
    {
        var requestedProvider = Provider;
        if (requestedProvider == ProviderBrand.Gemini)
        {
            return;
        }

        try
        {
            var icon = await ProviderBrandIconLoader.LoadAsync(requestedProvider).ConfigureAwait(true);
            if (Provider == requestedProvider)
            {
                _installedIcon = icon;
                InvalidateVisual();
            }
        }
        catch (Exception)
        {
            // Icon discovery is cosmetic. The vector fallback is the stable path.
            _installedIcon = null;
            InvalidateVisual();
        }
    }

    private static void OnProviderChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var control = (ProviderIcon)sender;
        control._installedIcon = null;
        control.InvalidateVisual();
        if (control.IsLoaded)
        {
            _ = control.LoadInstalledIconAsync();
        }
    }

    private static void DrawClaudeFallback(DrawingContext context, WpfRect bounds)
    {
        var radius = bounds.Width * 0.25;
        context.DrawRoundedRectangle(ClaudeGradient, ClaudeBorderPen, bounds, radius, radius);

        var center = new WpfPoint(bounds.Left + (bounds.Width * 0.5), bounds.Top + (bounds.Height * 0.5));
        var pen = new MediaPen(MediaBrushes.White, Math.Max(1.6, bounds.Width * 0.075))
        {
            StartLineCap = MediaPenLineCap.Round,
            EndLineCap = MediaPenLineCap.Round,
        };
        pen.Freeze();
        for (var index = 0; index < 12; index++)
        {
            var angle = ((index * 30) - 90) * Math.PI / 180;
            var inner = bounds.Width * (index % 2 == 0 ? 0.055 : 0.07);
            var outer = bounds.Width * (index % 3 == 0 ? 0.35 : 0.29);
            context.DrawLine(
                pen,
                new WpfPoint(center.X + (Math.Cos(angle) * inner), center.Y + (Math.Sin(angle) * inner)),
                new WpfPoint(center.X + (Math.Cos(angle) * outer), center.Y + (Math.Sin(angle) * outer)));
        }
    }

    private static void DrawCodexFallback(DrawingContext context, WpfRect bounds)
    {
        var radius = bounds.Width * 0.25;
        context.DrawRoundedRectangle(CodexTileBrush, CodexTileBorderPen, bounds, radius, radius);

        var cloudLeft = bounds.Left + (bounds.Width * 0.14);
        var cloudTop = bounds.Top + (bounds.Height * 0.20);
        var cloudWidth = bounds.Width * 0.72;
        var cloudHeight = bounds.Height * 0.60;
        context.DrawEllipse(CodexCloudGradient, null,
            new WpfPoint(cloudLeft + (cloudWidth * 0.28), cloudTop + (cloudHeight * 0.50)),
            cloudWidth * 0.28,
            cloudHeight * 0.38);
        context.DrawEllipse(CodexCloudGradient, null,
            new WpfPoint(cloudLeft + (cloudWidth * 0.51), cloudTop + (cloudHeight * 0.34)),
            cloudWidth * 0.33,
            cloudHeight * 0.34);
        context.DrawEllipse(CodexCloudGradient, null,
            new WpfPoint(cloudLeft + (cloudWidth * 0.74), cloudTop + (cloudHeight * 0.52)),
            cloudWidth * 0.29,
            cloudHeight * 0.36);
        context.DrawRoundedRectangle(
            CodexCloudGradient,
            null,
            new WpfRect(cloudLeft + (cloudWidth * 0.15), cloudTop + (cloudHeight * 0.43), cloudWidth * 0.70, cloudHeight * 0.42),
            cloudHeight * 0.20,
            cloudHeight * 0.20);

        var terminalPen = new MediaPen(MediaBrushes.White, Math.Max(1.3, bounds.Width * 0.06))
        {
            StartLineCap = MediaPenLineCap.Round,
            EndLineCap = MediaPenLineCap.Round,
            LineJoin = MediaPenLineJoin.Round,
        };
        terminalPen.Freeze();
        var x = bounds.Left + (bounds.Width * 0.39);
        var y = bounds.Top + (bounds.Height * 0.49);
        var step = bounds.Width * 0.09;
        context.DrawLine(terminalPen, new WpfPoint(x - step, y - step), new WpfPoint(x, y));
        context.DrawLine(terminalPen, new WpfPoint(x, y), new WpfPoint(x - step, y + step));
        context.DrawLine(
            terminalPen,
            new WpfPoint(bounds.Left + (bounds.Width * 0.56), bounds.Top + (bounds.Height * 0.61)),
            new WpfPoint(bounds.Left + (bounds.Width * 0.70), bounds.Top + (bounds.Height * 0.61)));
    }

    private static readonly Lazy<ImageSource> GeminiMark = new(LoadGeminiMark);

    private static ImageSource LoadGeminiMark()
    {
        // Large enough for a 36 point icon at 300% scaling.
        const int DecodedSize = 128;
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(
            "pack://application:,,,/ClaudeUsage.Windows;component/Resources/GeminiIcon.png");
        image.DecodePixelWidth = DecodedSize;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static readonly MediaLinearGradientBrush ClaudeGradient = Freeze(new MediaLinearGradientBrush(
        MediaColor.FromRgb(244, 113, 75),
        MediaColor.FromRgb(219, 83, 57),
        new WpfPoint(0, 0),
        new WpfPoint(1, 1)));

    private static readonly MediaPen ClaudeBorderPen = Freeze(new MediaPen(
        new MediaSolidColorBrush(MediaColor.FromArgb(28, 96, 43, 31)),
        0.7));

    private static readonly MediaSolidColorBrush CodexTileBrush = Freeze(new MediaSolidColorBrush(MediaColors.White));

    private static readonly MediaPen CodexTileBorderPen = Freeze(new MediaPen(
        new MediaSolidColorBrush(MediaColor.FromArgb(24, 27, 31, 36)),
        0.7));

    private static readonly MediaLinearGradientBrush CodexCloudGradient = Freeze(new MediaLinearGradientBrush(
        MediaColor.FromRgb(178, 153, 255),
        MediaColor.FromRgb(53, 75, 244),
        new WpfPoint(0.15, 0),
        new WpfPoint(0.85, 1)));

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}

internal static class ProviderBrandIconLoader
{
    private const string ClaudePackageFamily = "Claude_pzs8sxrjxfjjc";

    /// <summary>The largest picture in a program file. A 36 point icon needs 108 pixels at 300%.</summary>
    private const int ProgramIconSize = 256;

    private static readonly ConcurrentDictionary<ProviderBrand, Lazy<Task<ImageSource?>>> Cache = new();

    /// <summary>
    /// Windows prepares its icons during the first request and answers requests that arrive
    /// meanwhile with nothing, so there is only one at a time.
    /// </summary>
    private static readonly Lock ShellGate = new();

    public static Task<ImageSource?> LoadAsync(ProviderBrand provider) =>
        Cache.GetOrAdd(
            provider,
            static brand => new Lazy<Task<ImageSource?>>(
                () => Task.Run(() => Load(brand)),
                LazyThreadSafetyMode.ExecutionAndPublication)).Value;

    private static ImageSource? Load(ProviderBrand provider)
    {
        foreach (var path in CandidatePaths(provider).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path))
            {
                continue;
            }

            // The rule for Codex is made for the small picture. The large ChatGPT mark has a faint
            // blue glow that would pass for the Codex colours.
            if (provider == ProviderBrand.Codex
                && (ExtractShellIcon(path) is not { } small || !HasCodexBrandPalette(small)))
            {
                continue;
            }

            if (ExtractIcon(path) is { } icon)
            {
                return icon;
            }
        }

        return null;
    }

    private static bool HasCodexBrandPalette(ImageSource icon)
    {
        if (icon is not BitmapSource bitmap || bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0)
        {
            return false;
        }

        BitmapSource source = bitmap;
        if (source.Format != PixelFormats.Bgra32)
        {
            source = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            source.Freeze();
        }

        var stride = checked(source.PixelWidth * 4);
        var pixels = new byte[checked(stride * source.PixelHeight)];
        source.CopyPixels(pixels, stride, 0);
        return HasCodexBrandPalette(pixels);
    }

    internal static bool HasCodexBrandPalette(ReadOnlySpan<byte> bgraPixels)
    {
        var opaquePixels = 0;
        var codexBluePixels = 0;
        for (var index = 0; index + 3 < bgraPixels.Length; index += 4)
        {
            var blue = bgraPixels[index];
            var green = bgraPixels[index + 1];
            var red = bgraPixels[index + 2];
            var alpha = bgraPixels[index + 3];
            if (alpha < 32)
            {
                continue;
            }

            opaquePixels++;
            var maximum = Math.Max(red, Math.Max(green, blue));
            var minimum = Math.Min(red, Math.Min(green, blue));
            if (blue >= 130
                && blue >= green + 18
                && maximum - minimum >= 45)
            {
                codexBluePixels++;
            }
        }

        return opaquePixels > 0 && codexBluePixels * 50 >= opaquePixels;
    }

    /// <summary>"Claude Code" and "ClaudeUsage" are other programs, so Claude needs its exact name.</summary>
    internal static bool IsShortcutOf(ProviderBrand provider, string name) => provider == ProviderBrand.Claude
        ? name.Equals("Claude", StringComparison.OrdinalIgnoreCase)
        : name.Contains("codex", StringComparison.OrdinalIgnoreCase)
            || name.Contains("chatgpt", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> CandidatePaths(ProviderBrand provider)
    {
        var paths = new List<string>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var executableNames = provider == ProviderBrand.Claude
            ? new[] { "Claude.exe" }
            // The Windows Codex desktop app is hosted by ChatGPT.exe. A
            // codex.exe process is the CLI and does not carry the brand icon.
            : new[] { "ChatGPT.exe" };

        if (provider == ProviderBrand.Claude)
        {
            Add(paths, Path.Combine(local, "Programs", "Claude", "Claude.exe"));
            Add(paths, Path.Combine(local, "AnthropicClaude", "Claude.exe"));
            Add(paths, Path.Combine(local, "Claude", "Claude.exe"));
            Add(paths, Path.Combine(roaming, "Claude", "Claude.exe"));
            if (DesktopAppPackage.FindInstallPath(ClaudePackageFamily) is { } package)
            {
                Add(paths, Path.Combine(package, "app", "Claude.exe"));
            }
        }
        else
        {
            Add(paths, Path.Combine(local, "Programs", "Codex", "Codex.exe"));
            Add(paths, Path.Combine(local, "OpenAI", "Codex", "Codex.exe"));
            Add(paths, Path.Combine(local, "Programs", "ChatGPT", "ChatGPT.exe"));
            Add(paths, Path.Combine(local, "OpenAI", "ChatGPT", "ChatGPT.exe"));
        }

        // Prefer a real running binary or a Start-menu shortcut. Microsoft Store
        // execution aliases can exist as tiny proxy files whose shell icon is a
        // generic application tile rather than the provider brand.
        AddRunningApplicationPaths(paths, provider);
        AddStartMenuShortcuts(paths, provider);
        foreach (var executableName in executableNames)
        {
            AddAppPath(paths, executableName);
            Add(paths, Path.Combine(local, "Microsoft", "WindowsApps", executableName));
        }

        return paths;
    }

    private static void AddAppPath(ICollection<string> paths, string executableName)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                $@"Software\Microsoft\Windows\CurrentVersion\App Paths\{executableName}");
            if (key?.GetValue(null) is string path)
            {
                Add(paths, path.Trim('"'));
            }
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
        {
            // A protected registry view is equivalent to an app not being discoverable.
        }
    }

    private static void AddStartMenuShortcuts(ICollection<string> paths, ProviderBrand provider)
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        };

        foreach (var root in roots.Where(Directory.Exists))
        {
            try
            {
                foreach (var shortcut in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    if (IsShortcutOf(provider, Path.GetFileNameWithoutExtension(shortcut)))
                    {
                        Add(paths, shortcut);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Start-menu discovery is best effort.
            }
        }
    }

    private static void AddRunningApplicationPaths(ICollection<string> paths, ProviderBrand provider)
    {
        var processNames = provider == ProviderBrand.Claude
            ? new[] { "Claude" }
            : new[] { "ChatGPT" };
        foreach (var processName in processNames)
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                using (process)
                {
                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (provider != ProviderBrand.Claude || IsDesktopApplication(path))
                        {
                            Add(paths, path);
                        }
                    }
                    catch (Exception exception) when (
                        exception is InvalidOperationException
                            or System.ComponentModel.Win32Exception
                            or NotSupportedException)
                    {
                        // Cross-integrity process paths can be unavailable.
                    }
                }
            }
        }
    }

    /// <summary>
    /// Whether a program is the Claude desktop app. Claude Code runs under the same process name
    /// with an icon of its own, but without the web archive that every Electron app has.
    /// </summary>
    internal static bool IsDesktopApplication(string? path) =>
        Path.GetDirectoryName(path) is { Length: > 0 } folder
        && File.Exists(Path.Combine(folder, "resources", "app.asar"));

    /// <summary>The icon inside a program, or the smaller one that the shell shows for other files.</summary>
    internal static BitmapSource? ExtractIcon(string path) => ExtractProgramIcon(path) ?? ExtractShellIcon(path);

    private static BitmapSource? ExtractProgramIcon(string path)
    {
        var icons = new IntPtr[1];
        var count = PrivateExtractIcons(path, 0, ProgramIconSize, ProgramIconSize, icons, null, 1, 0);
        return count == 1 && icons[0] != IntPtr.Zero
            ? TakePicture(icons[0], BitmapSizeOptions.FromEmptyOptions())
            : null;
    }

    internal static BitmapSource? ExtractShellIcon(string path)
    {
        var info = new ShellFileInfo();
        IntPtr result;
        lock (ShellGate)
        {
            result = SHGetFileInfo(
                path,
                0,
                ref info,
                (uint)Marshal.SizeOf<ShellFileInfo>(),
                ShellIcon | LargeIcon);
        }

        return result != IntPtr.Zero && info.IconHandle != IntPtr.Zero
            ? TakePicture(info.IconHandle, BitmapSizeOptions.FromWidthAndHeight(64, 64))
            : null;
    }

    private static BitmapSource TakePicture(IntPtr icon, BitmapSizeOptions size)
    {
        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, size);
            source.Freeze();
            return source;
        }
        finally
        {
            _ = DestroyIcon(icon);
        }
    }

    private static void Add(ICollection<string> paths, string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            paths.Add(path);
        }
    }

    private const uint ShellIcon = 0x000000100;
    private const uint LargeIcon = 0x000000000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr IconHandle;
        public int IconIndex;
        public uint Attributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string? DisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string? TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(
        string path,
        uint fileAttributes,
        ref ShellFileInfo fileInfo,
        uint fileInfoSize,
        uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")]
    private static extern uint PrivateExtractIcons(
        string path,
        int firstIcon,
        int width,
        int height,
        [Out] IntPtr[] icons,
        [Out] uint[]? iconIds,
        uint iconCount,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr iconHandle);
}
