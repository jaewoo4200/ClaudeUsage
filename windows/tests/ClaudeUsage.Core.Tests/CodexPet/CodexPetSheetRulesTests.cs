using System.Buffers.Binary;
using ClaudeUsage.Core.CodexPet;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests.CodexPet;

public sealed class CodexPetSheetRulesTests
{
    [Theory]
    [InlineData(96, 117, 9, 9)]
    [InlineData(96, 117, null, 9)]
    [InlineData(1536, 1872, null, 9)]
    [InlineData(1536, 2288, null, 11)]
    [InlineData(1536, 2288, 11, 11)]
    [InlineData(96, 117, 11, null)]
    [InlineData(97, 117, 9, null)]
    [InlineData(1536, 208, null, null)]
    [InlineData(8192, 8192, null, null)]
    [InlineData(0, 0, null, null)]
    [InlineData(-96, -117, null, null)]
    [InlineData(int.MaxValue, int.MaxValue, null, null)]
    public void OnlySupportedSheetSizesHaveRows(int width, int height, int? expected, int? rows) =>
        Assert.Equal(rows, CodexPetSheetRules.Rows(width, height, expected));

    [Theory]
    [InlineData(PetMood.Calm, 0, 6)]
    [InlineData(PetMood.Refreshed, 3, 4)]
    [InlineData(PetMood.Sleepy, 5, 8)]
    [InlineData(PetMood.Tired, 5, 8)]
    [InlineData(PetMood.Waiting, 6, 6)]
    [InlineData(PetMood.Focused, 7, 6)]
    public void EachMoodLoopsThroughTheFramesOfItsRow(PetMood mood, int row, int frames)
    {
        for (var frame = 0; frame < frames * 2; frame++)
        {
            var start = CodexPetSheetRules.FrameDuration * frame;
            var expected = new CodexPetPose(row, frame % frames);

            Assert.Equal(expected, CodexPetSheetRules.Pose(mood, start));
            Assert.Equal(expected, CodexPetSheetRules.Pose(mood, start + TimeSpan.FromMilliseconds(159)));
        }
    }

    [Fact]
    public void AStillOrNegativeClockShowsTheFirstFrame()
    {
        foreach (var mood in Enum.GetValues<PetMood>())
        {
            Assert.Equal(0, CodexPetSheetRules.Pose(mood, TimeSpan.Zero).Column);
            Assert.Equal(0, CodexPetSheetRules.Pose(mood, TimeSpan.FromSeconds(-5)).Column);
        }
    }

    [Fact]
    public void ALongRunningClockStaysInsideTheSheet()
    {
        var clock = DateTime.UtcNow - new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.InRange(CodexPetSheetRules.Pose(PetMood.Focused, clock).Column, 0, 5);
        Assert.InRange(CodexPetSheetRules.Pose(PetMood.Tired, TimeSpan.MaxValue).Column, 0, 7);
    }

    [Fact]
    public void ImageSizesAreReadFromEverySupportedHeader()
    {
        Assert.Equal(new SpriteImageSize(1536, 2288), SpriteImageSize.Read(CodexPetFixtures.Png(1536, 2288)));
        Assert.Equal(new SpriteImageSize(1536, 2288), SpriteImageSize.Read(WebP("VP8X", header =>
        {
            header[24] = 0xFF;
            header[25] = 0x05;
            header[27] = 0xEF;
            header[28] = 0x08;
        })));
        Assert.Equal(new SpriteImageSize(1536, 2288), SpriteImageSize.Read(WebP("VP8L", header =>
        {
            header[20] = 0x2F;
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(21), 1535 | (2287 << 14) | (1u << 28));
        })));
        Assert.Equal(new SpriteImageSize(1536, 2288), SpriteImageSize.Read(WebP("VP8 ", header =>
        {
            ((ReadOnlySpan<byte>)[0x9D, 0x01, 0x2A]).CopyTo(header.AsSpan(23));
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(26), 1536 | (1 << 14));
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(28), 2288);
        })));
    }

    [Fact]
    public void OtherOrShortHeadersHaveNoSize()
    {
        Assert.Null(SpriteImageSize.Read([]));
        Assert.Null(SpriteImageSize.Read(CodexPetFixtures.Png(96, 117).AsSpan(0, 29)));
        Assert.Null(SpriteImageSize.Read(CodexPetFixtures.Png(0, 117)));
        Assert.Null(SpriteImageSize.Read(CodexPetFixtures.Png(-1, 117)));
        Assert.Null(SpriteImageSize.Read(WebP("ALPH", _ => { })));
        Assert.Null(SpriteImageSize.Read(WebP("VP8L", _ => { })));
        Assert.Null(SpriteImageSize.Read(WebP("VP8 ", _ => { })));
        Assert.Null(SpriteImageSize.Read("GIF89a and thirty more bytes of text"u8));
    }

    private static byte[] WebP(string chunk, Action<byte[]> fill)
    {
        var header = new byte[SpriteImageSize.HeaderLength];
        "RIFF"u8.CopyTo(header);
        "WEBP"u8.CopyTo(header.AsSpan(8));
        System.Text.Encoding.ASCII.GetBytes(chunk).CopyTo(header, 12);
        fill(header);
        return header;
    }
}
