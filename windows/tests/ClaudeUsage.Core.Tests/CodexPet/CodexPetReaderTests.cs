using ClaudeUsage.Core.CodexPet;

namespace ClaudeUsage.Core.Tests.CodexPet;

public sealed class CodexPetReaderTests : IDisposable
{
    private static readonly byte[] FullSheet = CodexPetFixtures.Png(1536, 2288);
    private static readonly byte[] Strip = CodexPetFixtures.Png(1536, 208);

    private readonly CodexPetFixtures _fixtures = new();

    public void Dispose() => _fixtures.Dispose();

    [Fact]
    public void CustomPetsNeedNoInstalledApp()
    {
        _fixtures.WritePet("demo", 2, sheet: CodexPetFixtures.Sheet(11));
        _fixtures.WriteConfig("custom:demo");

        Assert.Equal("Fixture Pet", Reader().Find()?.Name);
    }

    [Fact]
    public void AvatarsAreSearchedAfterPets()
    {
        _fixtures.WritePet(
            "demo",
            sheet: CodexPetFixtures.Sheet(9),
            folder: "avatars",
            manifest: "avatar.json",
            displayName: "Avatar");
        _fixtures.WriteConfig("custom:demo");
        Assert.Equal("Avatar", Reader().Find()?.Name);

        _fixtures.WritePet("demo", sheet: CodexPetFixtures.Sheet(9));
        Assert.Equal("Fixture Pet", Reader().Find()?.Name);
    }

    [Theory]
    [InlineData("pet_fixture")]
    [InlineData("uploaded:pet_fixture")]
    public void CloudPetsUseTheirLocalCopy(string selected)
    {
        _fixtures.WritePet("demo", 2, sheet: CodexPetFixtures.Sheet(11));
        _fixtures.WriteState(new Dictionary<string, object>
        {
            ["electron-persisted-atom-state"] = new Dictionary<string, object>
            {
                ["migrated-cloud-pet-ids-v1"] = new Dictionary<string, object>
                {
                    ["account-fixture"] = new Dictionary<string, string> { ["custom:demo"] = "pet_fixture" },
                },
            },
        });
        _fixtures.WriteConfig(selected);

        Assert.Equal(11, Reader().Find()?.Rows);
    }

    [Theory]
    [InlineData("unrecognized")]
    [InlineData("Codex")]
    [InlineData("custom:missing")]
    [InlineData("custom:../pets/demo")]
    [InlineData("pet_other")]
    public void AnUnknownSelectionNeverFallsBackToAnotherPet(string selected)
    {
        var archive = _fixtures.WriteArchive("webview.asar", ("codex-spritesheet-v1.webp", FullSheet));
        _fixtures.WriteConfig(selected);

        Assert.Null(Reader(archive).Find());
    }

    [Fact]
    public void WithoutASelectionTheBuiltInCodexPetIsShown()
    {
        var archive = _fixtures.WriteArchive("webview.asar", ("codex-spritesheet-v1.png", FullSheet));

        Assert.Equal("Codex", Reader(archive).Find()?.Name);
    }

    [Fact]
    public void ABuiltInSheetIsReadFromItsPlaceInTheArchive()
    {
        var sheet = CodexPetFixtures.Sheet(9);
        var archive = _fixtures.WriteArchive(
            "webview.asar",
            ("app.js", [1, 2, 3]),
            ("null-signal-spritesheet-v1.png", sheet));
        _fixtures.WriteConfig("null-signal");
        var reader = Reader(archive);

        var source = reader.Find();

        Assert.NotNull(source);
        Assert.Equal("Null-Signal", source.Name);
        Assert.Null(source.Rows);
        Assert.Equal(sheet, source.ReadBytes());
        Assert.Equal(source, reader.Find());

        // Cutting the sheet off must be noticed although the reader already knew the archive.
        File.WriteAllBytes(archive, File.ReadAllBytes(archive)[..^sheet.Length]);
        Assert.Null(reader.Find());
    }

    [Fact]
    public void TheOneRowStripIsSkippedEvenWhenItSortsFirst()
    {
        var archive = _fixtures.WriteArchive(
            "webview.asar",
            ("codex-spritesheet-v2.webp", FullSheet),
            ("codex-spritesheet-v1.webp", Strip),
            ("codex-spritesheet-v0.webp", [1, 2, 3]));

        var source = Reader(archive).Find();

        Assert.EndsWith("|codex-spritesheet-v2.webp", source?.Revision, StringComparison.Ordinal);
        Assert.Equal(FullSheet, source?.ReadBytes());
    }

    [Fact]
    public void ArchivesAreSearchedInOrderAndMayBeMissingOrUnrelated()
    {
        var missing = Path.Combine(_fixtures.Home, "missing.asar");
        var unrelated = _fixtures.WriteRawArchive("app.asar", new { files = new { main = new { size = 1 } } }, [0]);
        var first = _fixtures.WriteArchive("first.asar", ("codex-spritesheet-a.png", FullSheet));
        var second = _fixtures.WriteArchive("second.asar", ("codex-spritesheet-b.png", FullSheet));

        Assert.Equal(first, Reader(missing, unrelated, first, second).Find()?.FilePath);
        Assert.Equal(second, Reader(second, first).Find()?.FilePath);
        Assert.Null(Reader(missing, unrelated).Find());
    }

    [Fact]
    public void SwitchingBetweenBuiltInPetsAndUpdatingTheArchiveIsNoticed()
    {
        var archive = _fixtures.WriteArchive(
            "webview.asar",
            ("codex-spritesheet-v1.png", FullSheet),
            ("hoots-spritesheet-v1.png", FullSheet));
        var reader = Reader(archive);
        var before = reader.Find();
        _fixtures.WriteConfig("hoots");
        Assert.Equal("Hoots", reader.Find()?.Name);

        _fixtures.WriteConfig("codex");
        _fixtures.WriteArchive("webview.asar", ("codex-spritesheet-v2.png", CodexPetFixtures.Sheet(11)));

        var after = reader.Find();
        Assert.NotEqual(before?.Revision, after?.Revision);
        Assert.Equal(CodexPetFixtures.Sheet(11), after?.ReadBytes());
    }

    [Theory]
    [InlineData("size", 0)]
    [InlineData("size", 33_554_433)]
    [InlineData("size", 1_000)]
    [InlineData("offset", "-1")]
    [InlineData("offset", "99999999999999999999")]
    [InlineData("offset", "9223372036854775807")]
    [InlineData("offset", 0)]
    public void EntriesOutsideTheArchiveAreSkipped(string field, object value)
    {
        var entry = new Dictionary<string, object> { ["offset"] = "0", ["size"] = FullSheet.Length };
        entry[field] = value;
        var archive = _fixtures.WriteArchive(
            "webview.asar",
            new Dictionary<string, object> { ["codex-spritesheet-v1.png"] = entry },
            FullSheet);

        Assert.Null(Reader(archive).Find());
    }

    [Theory]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 4, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF })]
    [InlineData(new byte[] { 4, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0x7B })]
    [InlineData(new byte[] { 4, 0, 0, 0, 9, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0x7B, 0x7D })]
    [InlineData(new byte[] { 4, 0, 0, 0, 10, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0x5B, 0x5D })]
    public void DamagedArchivesHoldNoPet(byte[] bytes)
    {
        var archive = Path.Combine(_fixtures.Home, "webview.asar");
        File.WriteAllBytes(archive, bytes);

        Assert.Null(Reader(archive).Find());
    }

    [Fact]
    public void ReadingDoesNotBlockAnUpdateOfTheApp()
    {
        var archive = _fixtures.WriteArchive("webview.asar", ("codex-spritesheet-v1.png", FullSheet));
        using var update = new FileStream(
            archive,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete);

        Assert.NotNull(Reader(archive).Find());
    }

    private CodexPetReader Reader(params string[] archives) => new(_fixtures.Home, () => archives);
}
