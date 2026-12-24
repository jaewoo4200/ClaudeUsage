using System.Buffers.Binary;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>
/// Reads the pixel size of a PNG or WebP image from its first bytes, without decoding it. The
/// layouts come from the PNG specification and the WebP container and bitstream specifications.
/// </summary>
public readonly record struct SpriteImageSize(int Width, int Height)
{
    /// <summary>The number of leading bytes <see cref="Read"/> needs.</summary>
    public const int HeaderLength = 30;

    private const int WebPSizeMask = 0x3FFF;

    /// <summary>Null when the bytes are not the start of a PNG or WebP image.</summary>
    public static SpriteImageSize? Read(ReadOnlySpan<byte> header)
    {
        if (header.Length < HeaderLength)
        {
            return null;
        }

        if (header.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return Valid(
                BinaryPrimitives.ReadUInt32BigEndian(header[16..]),
                BinaryPrimitives.ReadUInt32BigEndian(header[20..]));
        }

        if (!header.StartsWith("RIFF"u8) || !header[8..].StartsWith("WEBP"u8))
        {
            return null;
        }

        var chunk = header.Slice(12, 4);
        if (chunk.SequenceEqual("VP8X"u8))
        {
            return Valid(1 + UInt24(header[24..]), 1 + UInt24(header[27..]));
        }

        if (chunk.SequenceEqual("VP8L"u8) && header[20] == 0x2F)
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(header[21..]);
            return Valid(1 + (bits & WebPSizeMask), 1 + ((bits >> 14) & WebPSizeMask));
        }

        if (chunk.SequenceEqual("VP8 "u8) && header[23..].StartsWith((ReadOnlySpan<byte>)[0x9D, 0x01, 0x2A]))
        {
            return Valid(
                (uint)(BinaryPrimitives.ReadUInt16LittleEndian(header[26..]) & WebPSizeMask),
                (uint)(BinaryPrimitives.ReadUInt16LittleEndian(header[28..]) & WebPSizeMask));
        }

        return null;
    }

    private static uint UInt24(ReadOnlySpan<byte> bytes) =>
        (uint)(bytes[0] | (bytes[1] << 8) | (bytes[2] << 16));

    private static SpriteImageSize? Valid(uint width, uint height) =>
        width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue
            ? new SpriteImageSize((int)width, (int)height)
            : null;
}
