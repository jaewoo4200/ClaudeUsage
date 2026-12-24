using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.CodexPet;

namespace ClaudeUsage.Core.Tests.CodexPet;

public sealed class CodexPetSelectionTests : IDisposable
{
    private readonly CodexPetFixtures _fixtures = new();

    public void Dispose() => _fixtures.Dispose();

    [Theory]
    [InlineData("selected-avatar-id = \"wrong\"\n[desktop]\n\"selected-avatar-id\" = \"custom:demo\" # chosen\n[other]\nselected-avatar-id = \"wrong-again\"", "custom:demo")]
    [InlineData("[desktop]\nselected-avatar-id = 'custom:local'", "custom:local")]
    [InlineData("  [desktop]  # app\r\n\tselected-avatar-id=\"a\\u0062c\"\r\n", "abc")]
    [InlineData("[desktop]\nselected-avatar-id = 'first'\nselected-avatar-id = 'second'", "first")]
    [InlineData("[unrelated]\nselected-avatar-id = 'codex'", null)]
    [InlineData("[desktop.window]\nselected-avatar-id = 'codex'", null)]
    [InlineData("[desktop]\nselected-avatar-id = invalid", null)]
    [InlineData("[desktop]\nselected-avatar-id = \"\\U0001F600\"", null)]
    [InlineData("[desktop]\n# selected-avatar-id = 'codex'", null)]
    [InlineData("", null)]
    public void ConfigSelectionReadsOnlyQuotedValuesInTheDesktopTable(string config, string? expected) =>
        Assert.Equal(expected, CodexPetSelection.SelectedIdInConfig(config));

    [Fact]
    public void ConfigWinsOverTheAppState()
    {
        _fixtures.WriteState(new Dictionary<string, object>
        {
            ["electron-persisted-atom-state"] = new Dictionary<string, object>
            {
                ["selected-avatar-id"] = "custom:legacy",
            },
            ["selected-avatar-id"] = "custom:oldest",
        });
        Assert.Equal("custom:legacy", CodexPetSelection.SelectedId(_fixtures.Home));

        _fixtures.WriteConfig("custom:new");

        Assert.Equal("custom:new", CodexPetSelection.SelectedId(_fixtures.Home));
    }

    [Fact]
    public void TheTopLevelStateValueIsTheLastResort()
    {
        _fixtures.WriteState(new Dictionary<string, object>
        {
            ["electron-persisted-atom-state"] = new Dictionary<string, object> { ["selected-avatar-id"] = 7 },
            ["selected-avatar-id"] = "custom:oldest",
        });

        Assert.Equal("custom:oldest", CodexPetSelection.SelectedId(_fixtures.Home));
    }

    [Fact]
    public void MissingOrUnusableFilesSelectNothing()
    {
        Assert.Null(CodexPetSelection.SelectedId(_fixtures.Home));
        Assert.Null(CodexPetSelection.SelectedId(Path.Combine(_fixtures.Home, "missing")));

        File.WriteAllText(Path.Combine(_fixtures.Home, ".codex-global-state.json"), "[1, 2");
        File.WriteAllBytes(
            Path.Combine(_fixtures.Home, "config.toml"),
            [.. "[desktop]\nselected-avatar-id = 'x'\n"u8, 0xFF, 0xFE]);
        Assert.Null(CodexPetSelection.SelectedId(_fixtures.Home));

        Directory.CreateDirectory(Path.Combine(_fixtures.Home, "folder", "config.toml"));
        Assert.Null(CodexPetSelection.SelectedId(Path.Combine(_fixtures.Home, "folder")));
    }

    [Fact]
    public void AByteOrderMarkDoesNotHideTheFirstLine()
    {
        File.WriteAllText(
            Path.Combine(_fixtures.Home, "config.toml"),
            "[desktop]\nselected-avatar-id = 'hoots'",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Assert.Equal("hoots", CodexPetSelection.SelectedId(_fixtures.Home));
    }

    [Fact]
    public void AnOversizedConfigIsNotRead()
    {
        File.WriteAllText(
            Path.Combine(_fixtures.Home, "config.toml"),
            "[desktop]\nselected-avatar-id = 'hoots'\n#" + new string('x', 2 * 1024 * 1024));

        Assert.Null(CodexPetSelection.SelectedId(_fixtures.Home));
    }

    [Fact]
    public void CloudPetsResolveOnlyToOneLocalCopy()
    {
        Assert.Equal(
            "custom:demo",
            LocalId("""{"electron-persisted-atom-state":{"migrated-cloud-pet-ids-v1":{"a":{"custom:demo":"pet_x"},"b":{"custom:demo":"pet_x"}}}}"""));
        Assert.Equal(
            "custom:demo",
            LocalId("""{"migrated-cloud-pet-ids-v1":{"a":{"custom:demo":"pet_x","codex":"pet_x"}}}"""));
        Assert.Null(LocalId("""{"migrated-cloud-pet-ids-v1":{"a":{"custom:demo":"pet_other"}}}"""));
        Assert.Null(LocalId("""{"migrated-cloud-pet-ids-v1":{"a":{"custom:one":"pet_x"},"b":{"custom:two":"pet_x"}}}"""));
        Assert.Null(LocalId("""{"migrated-cloud-pet-ids-v1":{"a":{"custom:demo":"pet_x","custom:odd":3}}}"""));
        Assert.Null(LocalId("""{"migrated-cloud-pet-ids-v1":"none"}"""));

        static string? LocalId(string state)
        {
            using var document = JsonDocument.Parse(state);
            return CodexPetSelection.LocalId("pet_x", document.RootElement);
        }
    }
}
