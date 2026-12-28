using System.Drawing;
using System.IO;

namespace ClaudeUsage.Windows.Services.Tray;

/// <summary>
/// Turns a square picture into an icon by way of an .ico file in memory. <c>Bitmap.GetHicon</c>
/// would be shorter, but it multiplies the colours with their transparency and Windows does that
/// again, which leaves dark edges on a light taskbar.
/// </summary>
internal static class IconFile
{
    private const int DirectorySize = 6 + 16;
    private const int BitmapHeaderSize = 40;
    private const short BitsPerPixel = 32;
    private const short IconType = 1;

    /// <summary>The caller owns the icon.</summary>
    public static Icon ToIcon(Bitmap picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        var size = picture.Width;

        // One bit per pixel in rows of whole 32-bit words. All zero, because the pixels have alpha.
        var mask = new byte[size * ((size + 31) / 32) * sizeof(int)];
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        WriteDirectory(writer, size, BitmapHeaderSize + (size * size * sizeof(int)) + mask.Length);
        WriteBitmapHeader(writer, size);
        for (var y = size - 1; y >= 0; y--)
        {
            for (var x = 0; x < size; x++)
            {
                writer.Write(picture.GetPixel(x, y).ToArgb());
            }
        }

        writer.Write(mask);
        writer.Flush();
        file.Position = 0;
        return new Icon(file, size, size);
    }

    private static void WriteDirectory(BinaryWriter writer, int size, int length)
    {
        writer.Write((short)0);
        writer.Write(IconType);
        writer.Write((short)1);

        writer.Write((byte)size);
        writer.Write((byte)size);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write(BitsPerPixel);
        writer.Write(length);
        writer.Write(DirectorySize);
    }

    private static void WriteBitmapHeader(BinaryWriter writer, int size)
    {
        writer.Write(BitmapHeaderSize);
        writer.Write(size);

        // Twice the height, for the picture and its mask.
        writer.Write(size * 2);
        writer.Write((short)1);
        writer.Write(BitsPerPixel);
        writer.Write(new byte[BitmapHeaderSize - 16]);
    }
}
