using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services.Tray;

namespace ClaudeUsage.Windows.Tests;

public sealed class TrayIconRendererTests
{
    private const int UserObjects = 1;
    private const int GdiObjects = 0;
    private static readonly int[] Sizes = [16, 20, 24, 28, 32, 40, 48];
    private static readonly string[] Texts = ["0", "7", "38", "88", "99", "100", "123", "…", "!", "—"];

    [Fact]
    public void EveryTextStaysInsideTheIconAndAboveTheProviderLine()
    {
        foreach (var size in Sizes)
        {
            foreach (var text in Texts)
            {
                foreach (var weight in Enum.GetValues<TrayTextWeight>())
                {
                    using var bitmap = TrayIconRenderer.Draw(Content(text, weight: weight), Dark(size));
                    var line = Rows(bitmap).Reverse().TakeWhile(row => row.All(color => color.A == 255)).Count();
                    var ink = Rows(bitmap).SkipLast(line).ToArray();

                    Assert.Equal(new Size(size, size), bitmap.Size);
                    Assert.InRange(line, size / 8, (size / 8) + 1);
                    Assert.True(ink.Any(row => row.Any(color => color.A > 100)), $"{text} is missing at {size}.");

                    // Round digits reach a little below the line they stand on.
                    Assert.All(ink[^1], color => Assert.InRange(color.A, 0, 100));
                    Assert.All(ink[0], color => Assert.Equal(0, color.A));
                }
            }
        }
    }

    [Fact]
    public void NumbersFillTheIconEvenAt16Pixels()
    {
        using var bitmap = TrayIconRenderer.Draw(Content("88"), Dark(16));

        var rows = Rows(bitmap).Take(13).Select(row => row.Count(color => color.A > 100)).ToArray();

        Assert.Equal(11, rows.Count(count => count > 0));
        Assert.True(rows.Max() >= 9);
    }

    [Theory]
    [InlineData(false, TrayTextTone.Normal, 0xFFFFFF)]
    [InlineData(false, TrayTextTone.Warning, 0xFF9F0A)]
    [InlineData(false, TrayTextTone.Danger, 0xFF453A)]
    [InlineData(false, TrayTextTone.Muted, 0xB8B8B8)]
    [InlineData(true, TrayTextTone.Normal, 0x000000)]
    [InlineData(true, TrayTextTone.Warning, 0xFF9500)]
    [InlineData(true, TrayTextTone.Danger, 0xFF3B30)]
    [InlineData(true, TrayTextTone.Muted, 0x616161)]
    public void TheNumberHasTheMacColourForTheTaskbar(bool isLight, object tone, int rgb)
    {
        using var bitmap = TrayIconRenderer.Draw(
            Content("88", (TrayTextTone)tone),
            new TaskbarAppearance(isLight, ContrastColor: null, 32));

        Assert.Contains(Rows(bitmap).Take(26).SelectMany(row => row), color => color.ToArgb() == (rgb | unchecked((int)0xFF000000)));
    }

    [Theory]
    [InlineData(UsageProvider.Claude, 0xDD5236)]
    [InlineData(UsageProvider.Codex, 0x5E6EFE)]
    [InlineData(UsageProvider.Gemini, 0x407AE3)]
    public void TheLineTellsTheProvider(UsageProvider provider, int rgb)
    {
        using var bitmap = TrayIconRenderer.Draw(Content("5", provider: provider), Dark(16));

        Assert.All(
            Enumerable.Range(0, 16),
            x => Assert.Equal(rgb | unchecked((int)0xFF000000), bitmap.GetPixel(x, 15).ToArgb()));
    }

    [Fact]
    public void HighContrastUsesOnlyTheTextColour()
    {
        using var bitmap = TrayIconRenderer.Draw(
            Content("95", TrayTextTone.Danger),
            new TaskbarAppearance(IsLight: false, Color.Yellow, 24));

        Assert.All(
            Rows(bitmap).SelectMany(row => row).Where(color => color.A == 255),
            color => Assert.Equal(Color.Yellow.ToArgb(), color.ToArgb()));
    }

    [Fact]
    public void DrawingAgainAndAgainLeaksNoHandles()
    {
        using (TrayIconRenderer.Render(Content("1"), Dark(16)))
        {
            // The first icon loads fonts that stay loaded.
        }

        var before = (Handles(GdiObjects), Handles(UserObjects));
        for (var reading = 0; reading < 200; reading++)
        {
            using var icon = TrayIconRenderer.Render(Content($"{reading % 101}"), Dark(16));
            Assert.Equal(16, icon.Width);
        }

        // Other tests may have left some behind for the garbage collector, so fewer is fine.
        Assert.InRange(Handles(GdiObjects), 0, before.Item1 + 5);
        Assert.InRange(Handles(UserObjects), 0, before.Item2 + 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheEdgesBlendIntoTheTaskbar(bool isLight)
    {
        var taskbar = isLight ? Color.White : Color.Black;
        var content = Content("38", TrayTextTone.Warning);
        var appearance = new TaskbarAppearance(isLight, ContrastColor: null, 16);
        using var picture = TrayIconRenderer.Draw(content, appearance);
        using var icon = TrayIconRenderer.Render(content, appearance);
        using var target = new Bitmap(16, 16);
        using (var graphics = Graphics.FromImage(target))
        {
            graphics.Clear(taskbar);
            graphics.DrawIcon(icon, 0, 0);
        }

        for (var index = 0; index < 16 * 16; index++)
        {
            var (x, y) = (index % 16, index / 16);
            var expected = Blend(picture.GetPixel(x, y), taskbar);
            var actual = target.GetPixel(x, y);
            Assert.Equal(expected.R, actual.R, 3.0);
            Assert.Equal(expected.G, actual.G, 3.0);
            Assert.Equal(expected.B, actual.B, 3.0);
        }
    }

    /// <summary>Set CLAUDEUSAGE_RENDER_DIR to a folder to look at the icons.</summary>
    [Fact]
    public void AllIconsCanBeLookedAt()
    {
        const int cell = 56;
        using var sheet = new Bitmap(cell * Texts.Length, cell * Sizes.Length * 2);
        using (var graphics = Graphics.FromImage(sheet))
        {
            for (var row = 0; row < Sizes.Length * 2; row++)
            {
                var isLight = row >= Sizes.Length;
                var size = Sizes[row % Sizes.Length];
                using var taskbar = new SolidBrush(isLight ? Color.FromArgb(0xEE, 0xF1, 0xF6) : Color.FromArgb(0x1C, 0x20, 0x26));
                graphics.FillRectangle(taskbar, 0, row * cell, sheet.Width, cell);
                for (var column = 0; column < Texts.Length; column++)
                {
                    var (tone, weight) = Texts[column] switch
                    {
                        "88" => (TrayTextTone.Warning, TrayTextWeight.Bold),
                        "99" or "100" or "123" => (TrayTextTone.Danger, TrayTextWeight.Heavy),
                        "!" => (TrayTextTone.Danger, TrayTextWeight.SemiBold),
                        "…" or "—" => (TrayTextTone.Muted, TrayTextWeight.SemiBold),
                        _ => (TrayTextTone.Normal, TrayTextWeight.SemiBold),
                    };
                    using var icon = TrayIconRenderer.Render(
                        Content(Texts[column], tone, weight, (UsageProvider)(column % 3)),
                        new TaskbarAppearance(isLight, ContrastColor: null, size));
                    graphics.DrawIcon(icon, (column * cell) + ((cell - size) / 2), (row * cell) + ((cell - size) / 2));
                }
            }
        }

        if (Environment.GetEnvironmentVariable("CLAUDEUSAGE_RENDER_DIR") is { Length: > 0 } directory)
        {
            _ = Directory.CreateDirectory(directory);
            sheet.Save(Path.Combine(directory, "tray-icons.png"));
        }

        Assert.True(Rows(sheet).SelectMany(row => row).Distinct().Count() > 100);
    }

    private static TrayIconContent Content(
        string text,
        object? tone = null,
        TrayTextWeight weight = TrayTextWeight.SemiBold,
        UsageProvider provider = UsageProvider.Claude) =>
        new(provider, text, tone is TrayTextTone given ? given : TrayTextTone.Normal, weight);

    private static TaskbarAppearance Dark(int size) => new(IsLight: false, ContrastColor: null, size);

    private static (double R, double G, double B) Blend(Color color, Color below)
    {
        double Mix(byte top, byte bottom) => bottom + ((top - bottom) * color.A / 255.0);
        return (Mix(color.R, below.R), Mix(color.G, below.G), Mix(color.B, below.B));
    }

    private static IEnumerable<Color[]> Rows(Bitmap bitmap) => Enumerable.Range(0, bitmap.Height)
        .Select(y => Enumerable.Range(0, bitmap.Width).Select(x => bitmap.GetPixel(x, y)).ToArray());

    private static int Handles(int kind)
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        return GetGuiResources(process.Handle, kind);
    }

    [DllImport("user32.dll")]
    private static extern int GetGuiResources(nint process, int kind);
}
