using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace ClaudeUsage.Windows.Services;

/// <summary>The app icon as a picture, for windows and notifications.</summary>
internal static class AppIconImage
{
    private static readonly Uri Source = new("/ClaudeUsage.Windows;component/Assets/App.ico", UriKind.Relative);

    /// <summary>The largest picture in the icon file.</summary>
    public static BitmapSource Load()
    {
        var resource = System.Windows.Application.GetResourceStream(Source)
            ?? throw new InvalidOperationException("The app icon resource is missing.");
        using var stream = resource.Stream;
        var frame = BitmapDecoder
            .Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad)
            .Frames
            .MaxBy(candidate => candidate.PixelWidth)!;
        frame.Freeze();
        return frame;
    }

    public static byte[] ToPng()
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Load()));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
