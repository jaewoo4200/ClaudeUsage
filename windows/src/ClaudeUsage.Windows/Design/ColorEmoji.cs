using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;

namespace ClaudeUsage.Windows.Design;

/// <summary>
/// Colour emoji for WPF, which only draws their outlines. The flat colour layers come from the
/// <c>COLR</c> and <c>CPAL</c> tables of the installed emoji font.
/// </summary>
internal sealed class ColorEmoji
{
    private const string EmojiFamily = "Segoe UI Emoji";
    private const string LayerTable = "COLR";
    private const string PaletteTable = "CPAL";
    private const ushort TextColorIndex = 0xFFFF;
    private const int BaseRecordSize = 6;
    private const int LayerRecordSize = 4;

    private static readonly Lazy<ColorEmoji?> Installed = new(Load);

    private readonly GlyphTypeface _typeface;
    private readonly byte[] _layers;
    private readonly byte[] _palette;

    private ColorEmoji(GlyphTypeface typeface, byte[] layers, byte[] palette)
    {
        _typeface = typeface;
        _layers = layers;
        _palette = palette;
    }

    /// <summary>
    /// A picture whose bounds are the emoji's own square, or null when the font has no colour
    /// version of it. Callers then show the character as text.
    /// </summary>
    public static ImageSource? Picture(string emoji) => Installed.Value?.Create(emoji);

    /// <summary>Splits a text into its words and the emoji it ends with, if there is one.</summary>
    public static (string Text, string? Emoji) SplitTrailing(string text)
    {
        var elements = StringInfo.ParseCombiningCharacters(text);
        if (elements.Length == 0)
        {
            return (text, null);
        }

        var last = text[elements[^1]..];
        return char.IsSurrogate(last[0]) || CharUnicodeInfo.GetUnicodeCategory(last, 0) == UnicodeCategory.OtherSymbol
            ? (text[..elements[^1]].TrimEnd(), last)
            : (text, null);
    }

    private static ColorEmoji? Load()
    {
        var typeface = new Typeface(
            new MediaFontFamily(EmojiFamily),
            System.Windows.FontStyles.Normal,
            System.Windows.FontWeights.Normal,
            System.Windows.FontStretches.Normal);
        if (!typeface.TryGetGlyphTypeface(out var glyphs))
        {
            return null;
        }

        using var stream = glyphs.GetFontStream();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        var font = copy.ToArray();
        return FindTable(font, LayerTable) is { } layers && FindTable(font, PaletteTable) is { } palette
            ? new ColorEmoji(glyphs, layers, palette)
            : null;
    }

    private static byte[]? FindTable(ReadOnlySpan<byte> font, string tag)
    {
        const int DirectoryStart = 12;
        const int EntrySize = 16;
        if (font.Length < DirectoryStart)
        {
            return null;
        }

        var count = BinaryPrimitives.ReadUInt16BigEndian(font[4..]);
        for (var index = 0; index < count; index++)
        {
            var start = DirectoryStart + (index * EntrySize);
            if (start + EntrySize > font.Length)
            {
                return null;
            }

            var entry = font.Slice(start, EntrySize);
            if (System.Text.Encoding.ASCII.GetString(entry[..4]) != tag)
            {
                continue;
            }

            var offset = BinaryPrimitives.ReadUInt32BigEndian(entry[8..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(entry[12..]);
            return offset + (long)length <= font.Length
                ? font.Slice((int)offset, (int)length).ToArray()
                : null;
        }

        return null;
    }

    private DrawingImage? Create(string emoji)
    {
        if (!_typeface.CharacterToGlyphMap.TryGetValue(char.ConvertToUtf32(emoji, 0), out var glyph)
            || FindLayers(glyph) is not { Count: > 0 } layers)
        {
            return null;
        }

        var drawing = new DrawingGroup();
        // A clear square of the advance width keeps every emoji the same size.
        var width = _typeface.AdvanceWidths[glyph];
        var top = -(_typeface.CapsHeight + width) / 2;
        drawing.Children.Add(new GeometryDrawing(
            System.Windows.Media.Brushes.Transparent,
            null,
            new RectangleGeometry(new System.Windows.Rect(0, top, width, width))));
        foreach (var (layer, color) in layers)
        {
            drawing.Children.Add(new GeometryDrawing(
                color.ToBrush(),
                null,
                _typeface.GetGlyphOutline(layer, 1, 1)));
        }

        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    private List<(ushort Glyph, MediaColor Color)>? FindLayers(ushort glyph)
    {
        const int HeaderSize = 14;
        if (_layers.Length < HeaderSize)
        {
            return null;
        }

        var baseCount = ReadUInt16(_layers, 2);
        var baseStart = ReadOffset(_layers, 4);
        var layerStart = ReadOffset(_layers, 8);
        for (var index = 0; index < baseCount; index++)
        {
            var record = baseStart + (index * BaseRecordSize);
            if (record + BaseRecordSize > _layers.Length || ReadUInt16(_layers, record) != glyph)
            {
                continue;
            }

            var first = ReadUInt16(_layers, record + 2);
            var count = ReadUInt16(_layers, record + 4);
            return ReadLayers(layerStart + (first * LayerRecordSize), count);
        }

        return null;
    }

    private List<(ushort Glyph, MediaColor Color)>? ReadLayers(int start, int count)
    {
        if (start + (count * LayerRecordSize) > _layers.Length)
        {
            return null;
        }

        var layers = new List<(ushort, MediaColor)>(count);
        for (var index = 0; index < count; index++)
        {
            var record = start + (index * LayerRecordSize);
            if (ReadColor(ReadUInt16(_layers, record + 2)) is not { } color)
            {
                return null;
            }

            layers.Add((ReadUInt16(_layers, record), color));
        }

        return layers;
    }

    private MediaColor? ReadColor(ushort entry)
    {
        const int HeaderSize = 12;
        if (entry == TextColorIndex)
        {
            return System.Windows.Media.Colors.Black;
        }

        if (_palette.Length < HeaderSize)
        {
            return null;
        }

        var record = ReadOffset(_palette, 8) + (entry * 4);
        return record + 4 <= _palette.Length
            ? MediaColor.FromArgb(_palette[record + 3], _palette[record + 2], _palette[record + 1], _palette[record])
            : null;
    }

    private static ushort ReadUInt16(byte[] table, int position) =>
        BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(position));

    private static int ReadOffset(byte[] table, int position) =>
        checked((int)BinaryPrimitives.ReadUInt32BigEndian(table.AsSpan(position)));
}
