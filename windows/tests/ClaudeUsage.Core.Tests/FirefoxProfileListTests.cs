using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Core.Tests;

public sealed class FirefoxProfileListTests
{
    private const string Root = @"C:\fixture\Mozilla\Firefox";

    [Fact]
    public void TheInstallationDefaultComesFirstThenTheGeneralDefault()
    {
        const string text = """
            [Install308046B0AF4A39CB]
            Default=Profiles/work.release
            Locked=1

            [Profile2]
            Name=spare
            IsRelative=1
            Path=Profiles/spare

            [Profile1]
            Name=default
            IsRelative=1
            Path=Profiles/old.default
            Default=1

            [Profile0]
            Name=work
            IsRelative=1
            Path=Profiles/work.release

            [General]
            StartWithLastProfile=1
            """;

        var profiles = FirefoxProfileList.Parse(text, Root);

        Assert.Equal(
        [
            new FirefoxProfile("work", Root + @"\Profiles\work.release"),
            new FirefoxProfile("default", Root + @"\Profiles\old.default"),
            new FirefoxProfile("spare", Root + @"\Profiles\spare"),
        ], profiles);
    }

    [Fact]
    public void AnAbsoluteLocalPathIsKept()
    {
        var profiles = FirefoxProfileList.Parse(
            "[Profile0]\r\nName=other\r\nIsRelative=0\r\nPath=D:\\Firefox\\other\\\r\n", Root);

        Assert.Equal([new FirefoxProfile("other", @"D:\Firefox\other")], profiles);
    }

    [Theory]
    [InlineData("0", @"\\server\share\profile")]
    [InlineData("0", @"\\?\C:\profile")]
    [InlineData("0", @"Profiles\not-absolute")]
    [InlineData("0", @"\rooted-only")]
    [InlineData("0", "C:drive-relative")]
    [InlineData("1", @"\\server\share\profile")]
    [InlineData("1", "")]
    public void ANetworkDeviceOrIncompletePathIsRefused(string isRelative, string path) =>
        Assert.Empty(FirefoxProfileList.Parse(
            $"[Profile0]\nName=fixture\nIsRelative={isRelative}\nPath={path}\n", Root));

    [Fact]
    public void EntriesWithoutANameAndRepeatedFoldersAreDropped()
    {
        const string text = """
            Path=orphan
            [Profile0]
            Path=Profiles/nameless
            IsRelative=1
            [Profile1]
            Name=first
            IsRelative=1
            Path=Profiles/same
            [Profile2]
            Name=second
            IsRelative=1
            Path=Profiles/SAME
            """;

        Assert.Equal("first", Assert.Single(FirefoxProfileList.Parse(text, Root)).Name);
    }

    [Fact]
    public void EmptyTextHasNoProfiles() => Assert.Empty(FirefoxProfileList.Parse(string.Empty, Root));
}
