using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Windows.Controls;

namespace ClaudeUsage.Windows.Tests;

public sealed class ProviderIconTests
{
    [Fact]
    public void CodexPaletteRejectsGenericMonochromeApplicationIcons()
    {
        var pixels = Enumerable.Repeat(new byte[] { 180, 180, 180, 255 }, 100)
            .SelectMany(pixel => pixel)
            .ToArray();

        Assert.False(ProviderBrandIconLoader.HasCodexBrandPalette(pixels));
    }

    [Fact]
    public void CodexPaletteAcceptsTheBluePurpleProviderMark()
    {
        var pixels = Enumerable.Repeat(new byte[] { 245, 245, 245, 255 }, 97)
            .SelectMany(pixel => pixel)
            .Concat(Enumerable.Repeat(new byte[] { 244, 75, 53, 255 }, 3)
                .SelectMany(pixel => pixel))
            .ToArray();

        Assert.True(ProviderBrandIconLoader.HasCodexBrandPalette(pixels));
    }

    [Theory]
    [InlineData(ProviderBrand.Claude, "Claude", true)]
    [InlineData(ProviderBrand.Claude, "claude", true)]
    [InlineData(ProviderBrand.Claude, "Claude Code", false)]
    [InlineData(ProviderBrand.Claude, "ClaudeUsage", false)]
    [InlineData(ProviderBrand.Codex, "Codex", true)]
    [InlineData(ProviderBrand.Codex, "ChatGPT", true)]
    [InlineData(ProviderBrand.Codex, "Claude", false)]
    public void OnlyTheShortcutOfTheAppCounts(ProviderBrand provider, string name, bool isExpected) =>
        Assert.Equal(isExpected, ProviderBrandIconLoader.IsShortcutOf(provider, name));

    /// <summary>
    /// The flyout asks for the icons of Claude and Codex together. Windows only fails while it
    /// prepares its icons, so this proves something when it is the first test of a process.
    /// </summary>
    [Fact]
    public void IconsThatAreAskedForTogetherAllArrive()
    {
        const int threadCount = 8;
        var program = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        var icons = new ImageSource?[threadCount];
        using var start = new Barrier(threadCount);
        var threads = Enumerable.Range(0, threadCount).Select(index => new Thread(() =>
        {
            start.SignalAndWait();
            icons[index] = ProviderBrandIconLoader.ExtractShellIcon(program);
        })).ToArray();

        Array.ForEach(threads, thread => thread.Start());
        Array.ForEach(threads, thread => thread.Join());

        Assert.All(icons, Assert.NotNull);
    }

    /// <summary>The widths of the Claude tile in the macOS 1.7.0 pictures, which show two pixels per point.</summary>
    [Theory]
    [InlineData(18, 32)]
    [InlineData(20, 34)]
    [InlineData(28, 46)]
    [InlineData(36, 64)]
    public void AnAppTileIsAsLargeAsOnTheMac(double size, int expected) => WpfTestHost.Run(() =>
    {
        foreach (var provider in new[] { ProviderBrand.Claude, ProviderBrand.Codex })
        {
            var drawn = DrawnArea(provider, size);
            var edge = ((size * 2) - expected) / 2;

            Assert.Equal(new Int32Rect((int)edge, (int)edge, expected, expected), drawn);
        }
    });

    [Fact]
    public void TheGeminiMarkKeepsTheWholeBox() => WpfTestHost.Run(() =>
        Assert.InRange(DrawnArea(ProviderBrand.Gemini, 28).Height, 48, 56));

    /// <summary>The part that is more than half covered, at 200% scaling. The control is not loaded, so it draws its own mark.</summary>
    private static Int32Rect DrawnArea(ProviderBrand provider, double size)
    {
        var icon = new ProviderIcon { Provider = provider, Width = size, Height = size };
        icon.Measure(new Size(size, size));
        icon.Arrange(new Rect(0, 0, size, size));
        var side = (int)size * 2;
        var bitmap = new RenderTargetBitmap(side, side, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(icon);
        var pixels = new byte[side * side * 4];
        bitmap.CopyPixels(pixels, side * 4, 0);
        var drawn = Enumerable.Range(0, side * side).Where(index => pixels[(index * 4) + 3] > 127).ToArray();
        var (left, right) = (drawn.Min(index => index % side), drawn.Max(index => index % side));
        var (top, bottom) = (drawn.Min(index => index / side), drawn.Max(index => index / side));
        return new Int32Rect(left, top, right - left + 1, bottom - top + 1);
    }

    [Fact]
    public void ClaudeCodeIsNotTakenForTheClaudeDesktopApp()
    {
        using var folder = new TemporaryFolder();
        var desktop = CreateFile(folder.PathOf("Claude", "app", "claude.exe"));
        CreateFile(folder.PathOf("Claude", "app", "resources", "app.asar"));
        var commandLine = CreateFile(folder.PathOf("claude-code", "2.1.0", "claude.exe"));

        Assert.True(ProviderBrandIconLoader.IsDesktopApplication(desktop));
        Assert.False(ProviderBrandIconLoader.IsDesktopApplication(commandLine));
        Assert.False(ProviderBrandIconLoader.IsDesktopApplication(null));
    }

    [Fact]
    public void TheIconOfAProgramIsSharpOnAScaledScreen()
    {
        const int AccountIconAtThreeHundredPercent = 108;

        var icon = ProviderBrandIconLoader.ExtractIcon(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));

        Assert.NotNull(icon);
        Assert.True(icon.PixelWidth >= AccountIconAtThreeHundredPercent, $"The icon is {icon.PixelWidth} pixels wide.");
        Assert.Equal(icon.PixelWidth, icon.PixelHeight);
    }

    [Fact]
    public void AFileWithoutAnIconInsideGetsTheOneOfTheShell()
    {
        using var folder = new TemporaryFolder();

        Assert.NotNull(ProviderBrandIconLoader.ExtractIcon(CreateFile(folder.PathOf("Claude.txt"))));
        Assert.Null(ProviderBrandIconLoader.ExtractIcon(folder.PathOf("missing", "Claude.exe")));
    }

    private static string CreateFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "invented");
        return path;
    }
}
