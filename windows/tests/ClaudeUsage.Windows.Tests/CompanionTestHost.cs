using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Themes, pictures and windows for the companion tests.</summary>
internal static class CompanionTestHost
{
    public static ResourceDictionary Theme(
        ThemeKind theme = ThemeKind.Hybrid,
        AppLanguage language = AppLanguage.English,
        AppearanceMode appearance = AppearanceMode.Light)
    {
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(TokenControlHost.Load("Resources/Colors.xaml"));
        ThemeResourceManager.ApplyResources(
            resources,
            new AppSettings { Theme = theme, Appearance = appearance, Language = language },
            highContrast: false);
        return resources;
    }

    /// <summary>The themes this build has a dictionary for.</summary>
    public static IReadOnlyList<ThemeKind> Themes() =>
    [
        .. Enum.GetValues<ThemeKind>().Where(theme =>
        {
            try
            {
                _ = Theme(theme);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }),
    ];

    /// <summary>Lays an element out at the size it asks for, or at the given width.</summary>
    public static void Layout(FrameworkElement element, double width = double.PositiveInfinity)
    {
        element.Measure(new Size(width, double.PositiveInfinity));
        element.Arrange(new Rect(element.DesiredSize));
        element.UpdateLayout();
    }

    /// <summary>The pixels of an element in the order blue, green, red, alpha.</summary>
    public static Picture Render(FrameworkElement element, double scale = 2)
    {
        Layout(element);
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth * scale),
            (int)Math.Ceiling(element.ActualHeight * scale),
            96 * scale,
            96 * scale,
            PixelFormats.Pbgra32);
        bitmap.Render(element);
        return Picture.From(bitmap);
    }

    /// <summary>Opens a small window that takes neither the focus nor a place in the taskbar.</summary>
    public static Window Open(FrameworkElement content)
    {
        var window = new Window
        {
            Width = 160,
            Height = 160,
            Left = 40,
            Top = 40,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Resources = Theme(),
            Content = content,
        };
        window.Show();
        Pump();
        return window;
    }

    /// <summary>Handles everything that waits on the dispatcher.</summary>
    public static void Pump() =>
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);

    public static bool WaitUntil(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > end)
            {
                return false;
            }

            Pump();
            Thread.Sleep(10);
        }

        return true;
    }

    public static SystemMotionSettings Motion(bool isEnabled = true) =>
        new(() => isEnabled, Dispatcher.CurrentDispatcher);

    public static ScreenState Screen() => new(_ => false);

    public static CompanionArtwork ArtworkOf(CompanionAvatar avatar)
    {
        if (avatar.Artwork is null)
        {
            Layout(avatar);
        }

        return avatar.Artwork ?? throw new InvalidOperationException("The avatar has no drawing.");
    }

    public static FrameworkElement Part(CompanionAvatar avatar, string automationId) =>
        Descendants(ArtworkOf(avatar).Root)
            .OfType<FrameworkElement>()
            .Single(element => AutomationProperties.GetAutomationId(element) == automationId);

    public static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            foreach (var descendant in Descendants(VisualTreeHelper.GetChild(root, index)))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>Whether a part, or a group around it, is moving now.</summary>
    public static bool IsMoving(CompanionAvatar avatar, string automationId)
    {
        var root = ArtworkOf(avatar).Root;
        for (DependencyObject? current = Part(avatar, automationId);
             current is UIElement element && !ReferenceEquals(element, root);
             current = VisualTreeHelper.GetParent(current))
        {
            if (element.HasAnimatedProperties || IsAnimated(element.RenderTransform))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsAnythingMoving(CompanionAvatar avatar) =>
        ArtworkOf(avatar).Channels.Any(channel => channel.Target.HasAnimatedProperties);

    public static string RepositoryFile(params string[] segments)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine([directory.FullName, .. segments]);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate {Path.Combine(segments)}.");
    }

    private static bool IsAnimated(Transform transform) =>
        ((IAnimatable)transform).HasAnimatedProperties
        || (transform is TransformGroup group && group.Children.Any(IsAnimated));
}

/// <summary>Pixels in the order blue, green, red, alpha.</summary>
internal sealed record Picture(int Width, int Height, byte[] Pixels)
{
    public static Picture From(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
        return new Picture(converted.PixelWidth, converted.PixelHeight, pixels);
    }

    public byte AlphaAt(int x, int y) => Pixels[(y * Width + x) * 4 + 3];

    /// <summary>The mean difference in a square, 0 for equal pictures and 1 for black against white.</summary>
    public double Difference(Picture other, int centerX, int centerY, int radius)
    {
        double sum = 0;
        for (var y = centerY - radius; y < centerY + radius; y++)
        {
            for (var x = centerX - radius; x < centerX + radius; x++)
            {
                for (var channel = 0; channel < 3; channel++)
                {
                    var index = (y * Width + x) * 4 + channel;
                    sum += Math.Abs(Pixels[index] - other.Pixels[index]);
                }
            }
        }

        return sum / (4.0 * radius * radius * 3 * 255);
    }
}
