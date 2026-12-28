using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>A pet with eight plain frames, and a record of what was asked for.</summary>
internal sealed class FakeCodexPetSource : ICodexPetSource
{
    private const double FrameSeconds = 0.16;
    private readonly ImageSource[] _frames = [.. Enumerable.Range(0, 8).Select(CreateFrame)];

    public event EventHandler? Changed;

    public string? PetName { get; private set; } = "Fixture Pet";

    public int RefreshCount { get; private set; }

    public Exception? RefreshFailure { get; init; }

    public List<(PetMood Mood, TimeSpan Time)> Requests { get; } = [];

    public ImageSource FrameAt(int index) => _frames[index];

    public ImageSource? Frame(PetMood mood, TimeSpan time)
    {
        Requests.Add((mood, time));
        return PetName is null ? null : _frames[(int)((long)(time.TotalSeconds / FrameSeconds) % _frames.Length)];
    }

    public Task RefreshAsync()
    {
        RefreshCount++;
        return RefreshFailure is null ? Task.CompletedTask : Task.FromException(RefreshFailure);
    }

    public void Choose(string? petName)
    {
        PetName = petName;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static BitmapSource CreateFrame(int index)
    {
        const int size = 16;
        var pixels = new byte[size * size * 4];
        for (var pixel = 0; pixel < pixels.Length; pixel += 4)
        {
            pixels[pixel] = (byte)(index * 30);
            pixels[pixel + 3] = 255;
        }

        var frame = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
        frame.Freeze();
        return frame;
    }
}
