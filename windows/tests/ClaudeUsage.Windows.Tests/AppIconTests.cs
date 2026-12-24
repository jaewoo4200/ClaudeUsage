using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class AppIconTests
{
    [Fact]
    public void ExecutableIconHasEverySizeWindowsAsksForWithClearCorners() => WpfTestHost.Run(() =>
    {
        var path = System.IO.Path.Combine(RepositoryRoot(), "windows", "src", "ClaudeUsage.Windows", "Assets", "App.ico");
        using var file = System.IO.File.OpenRead(path);
        var icon = new IconBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        Assert.Equal(
            [16, 20, 24, 32, 40, 48, 64, 128, 256],
            icon.Frames.Select(frame => frame.PixelWidth).Order());
        foreach (var frame in icon.Frames)
        {
            var pixels = new byte[frame.PixelWidth * frame.PixelHeight * 4];
            new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, frame.PixelWidth * 4, 0);
            Assert.True(pixels[3] < 32, $"{frame.PixelWidth}: opaque corner");
            // The orange bar in the middle row tells this artwork from the earlier letter icon.
            var middle = pixels.AsSpan(((frame.PixelHeight / 2 * frame.PixelWidth) + (frame.PixelWidth / 3)) * 4, 4);
            Assert.True(middle[2] > 200 && middle[2] > middle[0] + 100, $"{frame.PixelWidth}: missing orange bar");
        }
    });

    [Fact]
    public void SettingsLogoShowsTheArtworkInItsOwnColours() => WpfTestHost.Run(() =>
    {
        var logo = new AppLogo { Width = 40, Height = 40 };
        using var host = new WpfTestHost(new AppSettings { Theme = ThemeKind.Toss }, logo);
        host.Show();

        var pixels = WpfTestHost.Pixels(logo, out var width);

        Assert.Equal(40, width);
        Assert.Equal(0, pixels[0].A);
        Assert.Contains(pixels, pixel => pixel.R > 220 && pixel.G is > 90 and < 170 && pixel.B < 80);
    });

    [Fact]
    public void GeminiMarkIsBundledAndEveryProviderHasABrand() => WpfTestHost.Run(() =>
    {
        Assert.Equal(
            [ProviderBrand.Claude, ProviderBrand.Codex, ProviderBrand.Gemini],
            Enum.GetValues<UsageProvider>().Select(ProviderIcon.BrandOf));
        var icon = new ProviderIcon { Provider = ProviderBrand.Gemini, Width = 28, Height = 28 };
        using var host = new WpfTestHost(new AppSettings(), icon);
        host.Show();

        var pixels = WpfTestHost.Pixels(icon, out var width);

        // A four-pointed star: clear corners and a coloured centre.
        Assert.Equal(0, pixels[0].A);
        Assert.Equal(255, pixels[(14 * width) + 14].A);
        Assert.True(pixels[(14 * width) + 14].B > 150);
    });

    private static string RepositoryRoot()
    {
        for (var directory = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "global.json")))
            {
                return directory.FullName;
            }
        }

        throw new System.IO.DirectoryNotFoundException("The repository root was not found.");
    }
}
