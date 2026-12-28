using ClaudeUsage.Core.CodexPet;

namespace ClaudeUsage.Core.Tests.CodexPet;

public sealed class CodexPetFolderTests : IDisposable
{
    private readonly CodexPetFixtures _fixtures = new();

    public void Dispose() => _fixtures.Dispose();

    [Theory]
    [InlineData(1, 9)]
    [InlineData(2, 11)]
    public void BothManifestVersionsDeclareTheirRows(int version, int rows)
    {
        _fixtures.WritePet("demo", version, sheet: CodexPetFixtures.Sheet(rows));

        var source = Find("demo");

        Assert.NotNull(source);
        Assert.Equal("Fixture Pet", source.Name);
        Assert.Equal(rows, source.Rows);
        Assert.Equal(CodexPetFixtures.Sheet(rows), source.ReadBytes());
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("../outside")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a\nb")]
    [InlineData("a\0b")]
    [InlineData("a?b")]
    [InlineData("demo.")]
    [InlineData("demo ")]
    [InlineData("NUL")]
    [InlineData("con")]
    [InlineData("Com1.pet")]
    [InlineData("lpt9 .x")]
    public void UnsafeIdsAreRefused(string id)
    {
        Assert.False(CodexPetFolder.IsSafeId(id));
        Assert.Null(Find(id));
    }

    [Fact]
    public void IdsMayUseAnyLanguageButOnly128Characters()
    {
        Assert.True(CodexPetFolder.IsSafeId("고양이 1.0"));
        Assert.True(CodexPetFolder.IsSafeId("console"));
        Assert.True(CodexPetFolder.IsSafeId(new string('a', 128)));
        Assert.False(CodexPetFolder.IsSafeId(new string('a', 129)));
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("/tmp/image.png")]
    [InlineData("nested/../../outside.png")]
    [InlineData("C:\\outside.png")]
    [InlineData("nested\\sheet.png")]
    [InlineData("sheet.png:stream")]
    [InlineData("NUL")]
    [InlineData("")]
    [InlineData(".")]
    public void SheetPathsOutsideThePetFolderAreRefused(string path)
    {
        _fixtures.WritePet("unsafe", sheetPath: path);
        Directory.CreateDirectory(Path.Combine(_fixtures.Pets, "unsafe", "nested"));
        File.WriteAllBytes(Path.Combine(_fixtures.Pets, "outside.png"), CodexPetFixtures.Sheet(9));
        File.WriteAllBytes(Path.Combine(_fixtures.Pets, "unsafe", "nested", "sheet.png"), CodexPetFixtures.Sheet(9));

        Assert.Null(Find("unsafe"));
    }

    [Fact]
    public void ASheetInASubfolderIsAllowed()
    {
        _fixtures.WritePet("demo", sheetPath: "images/sheet.png", sheet: CodexPetFixtures.Sheet(9));

        Assert.EndsWith(@"\pets\demo\images\sheet.png", Find("demo")?.FilePath, StringComparison.Ordinal);
    }

    [Fact]
    public void FoldersLinkedToAnotherPlaceAreRefused()
    {
        var outside = _fixtures.WritePet("real", sheet: CodexPetFixtures.Sheet(9), folder: "outside");
        Directory.CreateDirectory(_fixtures.Pets);
        _fixtures.CreateJunction(Path.Combine(_fixtures.Pets, "linked"), outside);
        var pet = _fixtures.WritePet("inner", sheetPath: "images/spritesheet.png");
        _fixtures.CreateJunction(Path.Combine(pet, "images"), outside);

        Assert.True(File.Exists(Path.Combine(_fixtures.Pets, "linked", "pet.json")));
        Assert.True(File.Exists(Path.Combine(pet, "images", "spritesheet.png")));
        Assert.Null(Find("linked"));
        Assert.Null(Find("inner"));
    }

    [Fact]
    public void ALinkedCodexHomeStillWorks()
    {
        _fixtures.WritePet("demo", sheet: CodexPetFixtures.Sheet(9));
        var link = Path.Combine(_fixtures.Home, "home-link");
        _fixtures.CreateJunction(link, _fixtures.Pets);

        Assert.NotNull(CodexPetFolder.Find(link, "demo", "pet.json"));
    }

    [Fact]
    public void ALinkedSheetFileIsRefused()
    {
        var outside = _fixtures.WritePet("real", sheet: CodexPetFixtures.Sheet(9), folder: "outside");
        var pet = _fixtures.WritePet("filelink");
        try
        {
            File.CreateSymbolicLink(
                Path.Combine(pet, "spritesheet.png"),
                Path.Combine(outside, "spritesheet.png"));
        }
        catch (IOException)
        {
            // Windows allows this only with Developer Mode or administrator rights.
            return;
        }

        Assert.Null(Find("filelink"));
    }

    [Fact]
    public void UnknownVersionsAndBrokenManifestsAreRefused()
    {
        _fixtures.WritePet("future", version: 3, sheet: CodexPetFixtures.Sheet(9));
        var broken = _fixtures.WritePet("broken", sheet: CodexPetFixtures.Sheet(9));
        File.WriteAllText(Path.Combine(broken, "pet.json"), "{ not json");
        var list = _fixtures.WritePet("list", sheet: CodexPetFixtures.Sheet(9));
        File.WriteAllText(Path.Combine(list, "pet.json"), "[]");
        var empty = _fixtures.WritePet("empty", sheet: []);

        Assert.Null(Find("future"));
        Assert.Null(Find("broken"));
        Assert.Null(Find("list"));
        Assert.True(Directory.Exists(empty));
        Assert.Null(Find("empty"));
        Assert.Null(Find("missing"));
    }

    [Fact]
    public void AMinimalManifestUsesTheDefaults()
    {
        var pet = _fixtures.WritePet("demo");
        File.WriteAllText(Path.Combine(pet, "pet.json"), """{"spriteVersionNumber":"2","displayName":" "}""");
        File.WriteAllBytes(Path.Combine(pet, "spritesheet.webp"), CodexPetFixtures.Sheet(9));

        var source = Find("demo");

        Assert.Equal("demo", source?.Name);
        Assert.Equal(9, source?.Rows);
    }

    [Fact]
    public void LongNamesAreCutToEightyVisibleCharacters()
    {
        _fixtures.WritePet(
            "demo",
            sheet: CodexPetFixtures.Sheet(9),
            displayName: string.Concat(Enumerable.Repeat("👩‍👧", 90)));

        Assert.Equal(string.Concat(Enumerable.Repeat("👩‍👧", 80)), Find("demo")?.Name);
    }

    [Fact]
    public void TheRevisionChangesWithTheSheetAndTheManifest()
    {
        var pet = _fixtures.WritePet("demo", sheet: CodexPetFixtures.Sheet(9));
        var first = Find("demo")?.Revision;
        Assert.Equal(first, Find("demo")?.Revision);

        File.SetLastWriteTimeUtc(Path.Combine(pet, "pet.json"), new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var second = Find("demo")?.Revision;
        File.SetLastWriteTimeUtc(
            Path.Combine(pet, "spritesheet.png"),
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.NotEqual(first, second);
        Assert.NotEqual(second, Find("demo")?.Revision);
    }

    private CodexPetSource? Find(string id) => CodexPetFolder.Find(_fixtures.Pets, id, "pet.json");
}
