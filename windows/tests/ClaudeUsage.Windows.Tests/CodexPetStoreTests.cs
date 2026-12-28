using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClaudeUsage.Core.CodexPet;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using Xunit.Abstractions;

namespace ClaudeUsage.Windows.Tests;

public sealed class CodexPetStoreTests : IDisposable
{
    private const int CellWidth = 12;
    private const int CellHeight = 13;

    private readonly string _home = Path.Combine(Path.GetTempPath(), $"claudeusage-pet-store-{Guid.NewGuid():N}");
    private readonly Clock _clock = new();
    private readonly CodexPetStore _store;
    private readonly ITestOutputHelper _output;
    private int _changes;

    public CodexPetStoreTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_home);
        _store = new CodexPetStore(new CodexPetReader(_home, static () => []), _clock);
        _store.Changed += (_, _) => _changes++;
    }

    public void Dispose() => Directory.Delete(_home, recursive: true);

    [Theory]
    [InlineData(1, 9)]
    [InlineData(2, 11)]
    public async Task APetIsDecodedWithItsNameAndCells(int version, int rows)
    {
        WritePet("demo", version, SheetPng(rows));
        Select("demo");
        Assert.Null(_store.PetName);
        Assert.Null(_store.Frame(PetMood.Calm, TimeSpan.Zero));

        await _store.RefreshAsync();

        Assert.Equal("Fixture demo", _store.PetName);
        Assert.Equal(1, _changes);
        var frame = Assert.IsAssignableFrom<BitmapSource>(_store.Frame(PetMood.Focused, TimeSpan.FromSeconds(0.17)));
        Assert.True(frame.IsFrozen);
        Assert.Equal((CellWidth, CellHeight), (frame.PixelWidth, frame.PixelHeight));
        Assert.Equal(((double)CellWidth, (double)CellHeight), (frame.Width, frame.Height));
        Assert.Equal(CellColor(row: 7, column: 1), Pixel(frame, 0, 0));
        Assert.Equal(CellColor(row: 7, column: 1), Pixel(frame, CellWidth - 1, CellHeight - 1));
    }

    [Fact]
    public async Task TheSameCellIsCutOnlyOnce()
    {
        WritePet("demo", 1, SheetPng(9));
        Select("demo");
        await _store.RefreshAsync();

        var first = _store.Frame(PetMood.Calm, TimeSpan.Zero);

        Assert.NotNull(first);
        Assert.Same(first, _store.Frame(PetMood.Calm, TimeSpan.FromSeconds(0.96)));
        Assert.Same(_store.Frame(PetMood.Tired, TimeSpan.Zero), _store.Frame(PetMood.Sleepy, TimeSpan.Zero));
        Assert.NotSame(first, _store.Frame(PetMood.Calm, TimeSpan.FromSeconds(0.17)));
    }

    [Fact]
    public async Task RefreshesLessThanFourSecondsApartDoNothing()
    {
        await _store.RefreshAsync();
        WritePet("demo", 1, SheetPng(9));
        Select("demo");

        _clock.Advance(TimeSpan.FromSeconds(3.9));
        await _store.RefreshAsync();
        Assert.Null(_store.PetName);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        await _store.RefreshAsync();
        Assert.Equal("Fixture demo", _store.PetName);
    }

    [Fact]
    public async Task AnotherPetReplacesTheFramesAndNoPetClearsThem()
    {
        WritePet("one", 1, SheetPng(9));
        WritePet("two", 2, SheetPng(11, shade: 90));
        Select("one");
        await _store.RefreshAsync();
        var first = _store.Frame(PetMood.Calm, TimeSpan.Zero);

        await RefreshLaterAsync();
        Assert.Equal(1, _changes);
        Assert.Same(first, _store.Frame(PetMood.Calm, TimeSpan.Zero));

        Select("two");
        await RefreshLaterAsync();
        Assert.Equal(2, _changes);
        Assert.Equal("Fixture two", _store.PetName);
        var second = Assert.IsAssignableFrom<BitmapSource>(_store.Frame(PetMood.Calm, TimeSpan.Zero));
        Assert.Equal(CellColor(row: 0, column: 0, shade: 90), Pixel(second, 0, 0));

        Select("missing");
        await RefreshLaterAsync();
        Assert.Equal(3, _changes);
        Assert.Null(_store.PetName);
        Assert.Null(_store.Frame(PetMood.Calm, TimeSpan.Zero));
    }

    [Fact]
    public async Task ABrokenSheetIsNotRetriedUntilItChanges()
    {
        var good = SheetPng(9);
        var written = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var sheet = WritePet("demo", 1, new byte[good.Length]);
        File.SetLastWriteTimeUtc(sheet, written);
        Select("demo");
        await _store.RefreshAsync();
        Assert.Null(_store.PetName);
        Assert.Equal(0, _changes);

        // Same length and time, so the store has no reason to decode it again.
        File.WriteAllBytes(sheet, good);
        File.SetLastWriteTimeUtc(sheet, written);
        await RefreshLaterAsync();
        Assert.Null(_store.PetName);

        File.SetLastWriteTimeUtc(sheet, written.AddSeconds(1));
        await RefreshLaterAsync();
        Assert.Equal("Fixture demo", _store.PetName);
        Assert.Equal(1, _changes);
    }

    [Theory]
    [InlineData(1, 11)]
    [InlineData(2, 9)]
    public async Task ASheetThatDoesNotMatchItsVersionIsNotShown(int version, int rows)
    {
        WritePet("demo", version, SheetPng(rows));
        Select("demo");

        await _store.RefreshAsync();

        Assert.Null(_store.PetName);
    }

    [Fact]
    public async Task DamagedImageDataIsNotShown()
    {
        var png = SheetPng(9);
        Select("demo");
        foreach (var bytes in (byte[][])[[0], png[..20], png[..45], "RIFF----WEBPVP8L"u8.ToArray()])
        {
            WritePet("demo", 1, bytes);

            await RefreshLaterAsync();

            Assert.Null(_store.PetName);
        }
    }

    [Fact]
    public async Task TransparentPixelsStayTransparent()
    {
        WritePet("demo", 1, SheetPng(9, alpha: 0));
        Select("demo");

        await _store.RefreshAsync();

        var frame = Assert.IsAssignableFrom<BitmapSource>(_store.Frame(PetMood.Calm, TimeSpan.Zero));
        Assert.Equal(PixelFormats.Pbgra32, frame.Format);
        Assert.Equal(new byte[4], Pixel(frame, 3, 3));
    }

    [Fact]
    public void ChangesAreRaisedOnTheThreadThatAsked()
    {
        WritePet("demo", 1, SheetPng(9));
        Select("demo");
        var asking = 0;
        var raising = 0;
        ImageSource? frame = null;
        _store.Changed += (_, _) => raising = Environment.CurrentManagedThreadId;

        RunOnUiThread(async () =>
        {
            asking = Environment.CurrentManagedThreadId;
            await _store.RefreshAsync();
            frame = _store.Frame(PetMood.Calm, TimeSpan.Zero);
        });

        Assert.NotNull(frame);
        Assert.Equal(asking, raising);
    }

    [Fact]
    public void TheNewerArchiveOfTheDesktopAppIsSearchedFirst() =>
        Assert.Equal(
            [@"C:\pkg\app\resources\webview.asar", @"C:\pkg\app\resources\app.asar"],
            CodexPetStore.ArchivesIn(@"C:\pkg"));

    /// <summary>
    /// Decodes the pets that ship with the installed desktop app. Only its program files are read;
    /// the settings folder is an empty temporary one, so no user file is opened.
    /// </summary>
    [OptInFact("CLAUDEUSAGE_LIVE_PET_TEST")]
    public async Task ThePetsOfTheInstalledAppDecode()
    {
        var clock = Stopwatch.StartNew();
        var package = CodexDesktopPackage.FindInstallPath();
        _output.WriteLine($"package lookup: {clock.ElapsedMilliseconds} ms, found: {package is not null}");
        clock.Restart();
        CodexDesktopPackage.FindInstallPath();
        _output.WriteLine($"second package lookup: {clock.ElapsedMilliseconds} ms");
        Assert.NotNull(package);
        var reader = new CodexPetReader(_home, () => CodexPetStore.ArchivesIn(package));

        foreach (var id in (string[])
                 ["codex", "bsod", "dewey", "fireball", "hoots", "null-signal", "rocky", "seedy", "stacky"])
        {
            File.WriteAllText(Path.Combine(_home, "config.toml"), $"[desktop]\nselected-avatar-id = '{id}'");
            clock.Restart();
            var source = reader.Find();
            var found = clock.ElapsedMilliseconds;
            Assert.NotNull(source);
            clock.Restart();
            var sheet = await CodexPetSheet.DecodeAsync(source);
            Assert.NotNull(sheet);
            _output.WriteLine(
                $"{source.Name}: {Path.GetFileName(source.FilePath)}, {source.Length} bytes, "
                + $"{sheet.Width}x{sheet.Height}, {sheet.Rows} rows, "
                + $"found in {found} ms, decoded in {clock.ElapsedMilliseconds} ms");
            Assert.Contains(sheet.Pixels, value => value != 0);
        }
    }

    private Task RefreshLaterAsync()
    {
        _clock.Advance(TimeSpan.FromSeconds(5));
        return _store.RefreshAsync();
    }

    private void Select(string id) =>
        File.WriteAllText(Path.Combine(_home, "config.toml"), $"[desktop]\nselected-avatar-id = 'custom:{id}'");

    private string WritePet(string id, int version, byte[] sheet)
    {
        var folder = Path.Combine(_home, "pets", id);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(
            Path.Combine(folder, "pet.json"),
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                displayName = $"Fixture {id}",
                spriteVersionNumber = version,
                spritesheetPath = "sheet.png",
            }));
        var path = Path.Combine(folder, "sheet.png");
        File.WriteAllBytes(path, sheet);
        return path;
    }

    /// <summary>A sheet whose every cell has its own colour, so a wrong crop is noticed.</summary>
    private static byte[] SheetPng(int rows, byte shade = 200, byte alpha = 255)
    {
        const int width = CellWidth * CodexPetSheetRules.Columns;
        var height = CellHeight * rows;
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                byte[] color = [.. CellColor(y / CellHeight, x / CellWidth, shade)[..3], alpha];
                color.CopyTo(pixels, ((y * width) + x) * 4);
            }
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(
            BitmapSource.Create(width, height, 72, 72, PixelFormats.Bgra32, null, pixels, width * 4)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static byte[] CellColor(int row, int column, byte shade = 200) =>
        [(byte)(row * 20), (byte)(column * 30), shade, 255];

    private static byte[] Pixel(BitmapSource image, int x, int y)
    {
        var pixel = new byte[4];
        image.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return pixel;
    }

    private static void RunOnUiThread(Func<Task> action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            _ = RunAsync();
            Dispatcher.Run();

            async Task RunAsync()
            {
                try
                {
                    await action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    dispatcher.InvokeShutdown();
                }
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The UI thread did not finish.");
        Assert.Null(failure);
    }

    private sealed class Clock : TimeProvider
    {
        private long _timestamp = 1;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _timestamp;

        public void Advance(TimeSpan duration) => _timestamp += duration.Ticks;
    }
}
