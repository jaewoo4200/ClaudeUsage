using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeUsage.Core.CodexPet;
using Imaging = global::Windows.Graphics.Imaging;
using InMemoryRandomAccessStream = global::Windows.Storage.Streams.InMemoryRandomAccessStream;

namespace ClaudeUsage.Windows.Services;

/// <summary>A decoded pet sheet: premultiplied BGRA pixels, top row first.</summary>
internal sealed record CodexPetSheet(string Name, int Width, int Height, int Rows, byte[] Pixels)
{
    private const int BytesPerPixel = 4;
    private const double DotsPerInch = 96;

    public int CellWidth => Width / CodexPetSheetRules.Columns;

    public int CellHeight => Height / Rows;

    /// <summary>
    /// Decodes with Windows Imaging, which reads PNG itself and WebP through the codec package of
    /// Windows. Null when the size is not that of a pet sheet, the image is broken, or the codec
    /// is not installed. The size is checked before any pixel is decoded.
    /// </summary>
    public static async Task<CodexPetSheet?> DecodeAsync(CodexPetSource source)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(source.ReadBytes().AsBuffer());
            stream.Seek(0);
            var decoder = await Imaging.BitmapDecoder.CreateAsync(stream);
            var width = checked((int)decoder.PixelWidth);
            var height = checked((int)decoder.PixelHeight);
            if (CodexPetSheetRules.Rows(width, height, source.Rows) is not { } rows)
            {
                return null;
            }

            var data = await decoder.GetPixelDataAsync(
                Imaging.BitmapPixelFormat.Bgra8,
                Imaging.BitmapAlphaMode.Premultiplied,
                new Imaging.BitmapTransform(),
                Imaging.ExifOrientationMode.IgnoreExifOrientation,
                Imaging.ColorManagementMode.ColorManageToSRgb);
            var pixels = data.DetachPixelData();
            return pixels.Length == width * height * BytesPerPixel
                ? new CodexPetSheet(source.Name, width, height, rows, pixels)
                : null;
        }
        catch (Exception exception) when (IsUndecodable(exception))
        {
            Debug.WriteLine($"Codex pet sheet could not be decoded: {exception.GetType().Name}");
            return null;
        }
    }

    /// <summary>A frozen copy of one cell. It does not keep the sheet alive.</summary>
    public BitmapSource Cell(CodexPetPose pose)
    {
        var cellStride = CellWidth * BytesPerPixel;
        var sheetStride = Width * BytesPerPixel;
        var start = (pose.Row * CellHeight * sheetStride) + (pose.Column * cellStride);
        var cell = new byte[cellStride * CellHeight];
        for (var line = 0; line < CellHeight; line++)
        {
            Pixels.AsSpan(start + (line * sheetStride), cellStride).CopyTo(cell.AsSpan(line * cellStride));
        }

        var frame = BitmapSource.Create(
            CellWidth,
            CellHeight,
            DotsPerInch,
            DotsPerInch,
            PixelFormats.Pbgra32,
            palette: null,
            cell,
            cellStride);
        frame.Freeze();
        return frame;
    }

    // Windows Imaging reports a missing codec and broken data as COM errors.
    private static bool IsUndecodable(Exception exception) => exception
        is COMException
        or IOException
        or UnauthorizedAccessException
        or ArgumentException
        or NotSupportedException
        or InvalidOperationException
        or OverflowException;
}
