using System.Text.Json;
using ClaudeUsage.Core.Updates;

namespace ClaudeUsage.Core.Tests;

public sealed class WindowsReleaseSelectorTests
{
    private const string PageRoot = "https://github.com/jaewoo4200/ClaudeUsage/releases/tag/";

    [Fact]
    public void StableVersionsUseNumericOrdering()
    {
        Assert.True(Version("v1.9.0") < Version("1.10.0"));
        Assert.True(Version("1.8.10") > Version("1.8.9"));
        Assert.True(Version("2.0.0") > Version("1.99.99"));
        Assert.Equal(Version("v1.7.0"), Version("1.7.0"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.7")]
    [InlineData("1.7.0-beta")]
    [InlineData("0.1.0-alpha")]
    [InlineData("windows-1.7.0")]
    [InlineData("1.7.-1")]
    [InlineData("x1.7.0")]
    [InlineData("vv1.7.0")]
    [InlineData("1.7.0.0")]
    [InlineData("1..0")]
    [InlineData(" 1.7.0")]
    [InlineData("1.7.0\0")]
    [InlineData("1.7.\u0661")]
    [InlineData("1.7.999999999999999999999")]
    public void AnythingButThreeNumbersIsNotAStableVersion(string? text)
    {
        Assert.False(ReleaseVersion.TryParse(text, out var version));
        Assert.Null(version);
    }

    [Fact]
    public void AnUpdateIsOfferedOnlyWhenItIsNewer()
    {
        var update = WindowsReleaseSelector.FindUpdate([Release()], "1.6.3");

        Assert.NotNull(update);
        Assert.Equal("windows-v1.7.0", update.Tag);
        Assert.Equal("v1.7.0", update.DisplayVersion);
        Assert.Equal(PageRoot + "windows-v1.7.0", update.ReleasePage.AbsoluteUri);
        Assert.Null(WindowsReleaseSelector.FindUpdate([Release()], "1.7.0"));
        Assert.Null(WindowsReleaseSelector.FindUpdate([Release()], "1.8.0"));
    }

    [Fact]
    public void APrereleaseBuildIsNeverComparedWithStableReleases() =>
        Assert.Null(WindowsReleaseSelector.FindUpdate([Release()], "0.1.0-alpha"));

    [Fact]
    public void DraftsAndPrereleasesAreNotOffered()
    {
        Assert.Null(WindowsReleaseSelector.FindUpdate([Release() with { Prerelease = true }], "1.6.3"));
        Assert.Null(WindowsReleaseSelector.FindUpdate([Release() with { Draft = true }], "1.6.3"));
    }

    [Theory]
    [InlineData("ClaudeUsage-1.7.0.dmg", 4000)]
    [InlineData("ClaudeUsage-Windows-1.7.0-win-x64.msix", 4000)]
    [InlineData("ClaudeUsage-Windows-1.7.1-win-x64.zip", 4000)]
    [InlineData("ClaudeUsage-Windows-1.7.0-win-x64.zip", 0)]
    public void AReleaseWithoutTheWindowsDownloadIsNotOffered(string assetName, long size) =>
        Assert.Null(WindowsReleaseSelector.FindUpdate(
            [Release() with { Assets = [new PublishedReleaseAsset(assetName, size)] }],
            "1.6.3"));

    [Theory]
    [InlineData("https://example.com/installer")]
    [InlineData("https://github.com/another/repo/releases/tag/windows-v1.7.0")]
    [InlineData("http://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0")]
    [InlineData("https://github.com:443/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0")]
    [InlineData("https://github.com:8443/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0")]
    [InlineData("https://user:pass@github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0")]
    [InlineData("https://github.com.evil.example/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0")]
    [InlineData("https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0?next=x")]
    [InlineData("https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0#top")]
    [InlineData("https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.6.0")]
    [InlineData(null)]
    public void OnlyTheExactReleasePageIsTrusted(string? address) =>
        Assert.Null(WindowsReleaseSelector.FindUpdate([Release() with { HtmlUrl = address }], "1.6.3"));

    [Theory]
    [InlineData("v9.9.9")]
    [InlineData("windows-9.9.9")]
    [InlineData("windows-vv9.9.9")]
    [InlineData("windows-v9.9.9-alpha")]
    [InlineData("windows-v9.9")]
    [InlineData(null)]
    public void OtherTagsAreIgnoredEvenWhenTheyComeFirst(string? tag)
    {
        var other = Release() with
        {
            TagName = tag,
            HtmlUrl = PageRoot + tag,
            Assets =
            [
                new PublishedReleaseAsset("ClaudeUsage-9.9.9.dmg", 4000),
                new PublishedReleaseAsset("ClaudeUsage-Windows-9.9.9-win-x64.zip", 4000),
            ],
        };

        Assert.Equal(
            "windows-v1.7.0",
            WindowsReleaseSelector.FindUpdate([other, Release()], "1.6.3")?.Tag);
        Assert.Null(WindowsReleaseSelector.FindUpdate([other], "1.6.3"));
    }

    [Fact]
    public void TheHighestWindowsVersionWinsRegardlessOfOrder()
    {
        PublishedRelease[] releases = [Release("1.9.0"), Release("1.10.0"), Release("1.8.2")];

        Assert.Equal("v1.10.0", WindowsReleaseSelector.FindUpdate(releases, "1.8.2")?.DisplayVersion);
    }

    [Fact]
    public void AnIncompleteNewestReleaseDoesNotHideACompleteOne()
    {
        PublishedRelease[] releases = [Release("1.10.0") with { Assets = null }, Release("1.9.0")];

        Assert.Equal("v1.9.0", WindowsReleaseSelector.FindUpdate(releases, "1.8.2")?.DisplayVersion);
    }

    [Fact]
    public void TheGitHubAnswerIsReadAsAReleaseList()
    {
        var releases = PublishedRelease.ParseList(
            """
            [
              {"tag_name":"v9.9.9","html_url":"https://github.com/jaewoo4200/ClaudeUsage/releases/tag/v9.9.9",
               "draft":false,"prerelease":false,"assets":[{"name":"ClaudeUsage-9.9.9.dmg","size":10}]},
              null,
              {"tag_name":"windows-v1.7.0",
               "html_url":"https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.7.0",
               "draft":false,"prerelease":false,"author":{"login":"someone"},
               "assets":[null,{"name":"ClaudeUsage-Windows-1.7.0-win-x64.zip","size":4000,"state":"uploaded"}]}
            ]
            """u8);

        Assert.Equal(2, releases.Count);
        Assert.Equal("windows-v1.7.0", WindowsReleaseSelector.FindUpdate(releases, "1.6.3")?.Tag);
    }

    [Theory]
    [InlineData("{\"message\":\"API rate limit exceeded\"}")]
    [InlineData("null")]
    [InlineData("<html></html>")]
    [InlineData("")]
    public void AnythingButAListIsAnError(string json) =>
        Assert.ThrowsAny<JsonException>(() =>
            PublishedRelease.ParseList(System.Text.Encoding.UTF8.GetBytes(json)));

    private static ReleaseVersion Version(string text)
    {
        Assert.True(ReleaseVersion.TryParse(text, out var version));
        return version;
    }

    private static PublishedRelease Release(string version = "1.7.0") => new(
        $"windows-v{version}",
        $"{PageRoot}windows-v{version}",
        Draft: false,
        Prerelease: false,
        [new PublishedReleaseAsset(WindowsReleaseSelector.PortableAssetName(version), 4000)]);
}
