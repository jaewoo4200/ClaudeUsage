using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class FirefoxSessionSourceTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly string _root;
    private readonly List<ProcessStartInfo> _started = [];

    public FirefoxSessionSourceTests()
    {
        _root = _folder.PathOf("Firefox");
        AddProfile("Profiles/work.release");
        AddProfile("Profiles/spare");
        Directory.CreateDirectory(Path.Combine(_root, "Profiles", "empty"));
        File.WriteAllText(Path.Combine(_root, "profiles.ini"), """
            [Install308046B0AF4A39CB]
            Default=Profiles/work.release
            [Profile2]
            Name=empty
            IsRelative=1
            Path=Profiles/empty
            [Profile1]
            Name=spare
            IsRelative=1
            Path=Profiles/spare
            Default=1
            [Profile0]
            Name=-work "one"
            IsRelative=1
            Path=Profiles/work.release
            """);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ProfilesWithACookieFileAreListedWithTheInstalledDefaultFirst()
    {
        var stores = Source().Discover("firefox");

        Assert.Equal(["Firefox -work \"one\"", "Firefox spare"], stores.Select(store => store.Label));
        Assert.All(stores, store =>
        {
            Assert.Equal(("firefox", "firefox"), (store.BrowserId, store.StoreKind));
            Assert.Equal(Path.Combine(store.ProfileId, "cookies.sqlite"), store.DatabasePath);
        });
    }

    [Fact]
    public void OtherBrowsersAndMissingListsHaveNoProfiles()
    {
        Assert.Empty(Source().Discover("chrome"));
        Assert.Empty(new FirefoxProfileCatalog([_folder.PathOf("nowhere")]).Discover());
    }

    [Fact]
    public void ListingDoesNotOpenACookieFile()
    {
        var cookies = Path.Combine(_root, "Profiles", "spare", "cookies.sqlite");
        using var locked = new FileStream(cookies, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Equal(2, Source().Discover("firefox").Count);
    }

    [Fact]
    public void SignInOpensTheChosenProfileWithSeparateArguments()
    {
        var source = Source();
        var store = source.Discover("firefox")[0];

        source.OpenLogin(store, BrowserSessionProvider.Gemini, 3);
        source.OpenLogin(null, BrowserSessionProvider.Claude, 0);
        source.OpenLogin(store with { ProfileId = @"C:\gone" }, BrowserSessionProvider.Claude, 0);

        Assert.Equal(
            ["-P", "-work \"one\"", "https://gemini.google.com/usage?authuser=3"],
            _started[0].ArgumentList);
        Assert.Equal(["https://claude.ai/login"], _started[1].ArgumentList);
        Assert.Equal(["https://claude.ai/login"], _started[2].ArgumentList);
        Assert.All(_started, information =>
        {
            Assert.Equal(@"C:\fixture\firefox.exe", information.FileName);
            Assert.False(information.UseShellExecute);
            Assert.Empty(information.Arguments);
        });
    }

    [Fact]
    public void AMissingOrRefusedFirefoxIsUnavailable()
    {
        AssertUnavailable(new FirefoxLauncher(() => null, _ => true));
        AssertUnavailable(new FirefoxLauncher(() => "firefox.exe", _ => false));
        AssertUnavailable(new FirefoxLauncher(() => "firefox.exe", _ => throw new Win32Exception(5)));
    }

    [Theory]
    [InlineData("claudeusage", "firefox", @"C:\fixture", @"C:\fixture\cookies.sqlite")]
    [InlineData("firefox", "webview2", @"C:\fixture", @"C:\fixture\cookies.sqlite")]
    [InlineData("firefox", "firefox", @"C:\fixture", @"C:\other\cookies.sqlite")]
    [InlineData("firefox", "firefox", @"C:\fixture", @"C:\fixture\key4.db")]
    [InlineData("firefox", "firefox", @"\\server\share", @"\\server\share\cookies.sqlite")]
    public async Task AStoreThatIsNotAFirefoxCookieFileIsRefused(
        string browserId,
        string storeKind,
        string profileId,
        string databasePath)
    {
        var store = new BrowserSessionStore(browserId, profileId, storeKind, "Fixture", databasePath);

        var exception = await Assert.ThrowsAsync<BrowserSessionException>(() =>
            Source().ReadAsync(store, BrowserSessionProvider.Claude, allowInteraction: true));

        Assert.Equal(BrowserSessionError.BrowserUnavailable, exception.Error);
    }

    [Fact]
    public async Task OneProfileIsReadWithoutLookingAtTheOthers()
    {
        var source = Source();
        var stores = source.Discover("firefox");
        File.Delete(stores[0].DatabasePath);
        using (var database = new FirefoxFixtureDatabase(stores[0].DatabasePath))
        {
            database.Insert("claude.ai", "sessionKey", "chosen");
        }

        var records = await source.ReadAsync(stores[0], BrowserSessionProvider.Claude, allowInteraction: false);

        Assert.Equal("chosen", Assert.Single(records).Value);
        var other = await Assert.ThrowsAsync<BrowserSessionException>(() =>
            source.ReadAsync(stores[1], BrowserSessionProvider.Claude, allowInteraction: false));
        Assert.Equal(BrowserSessionError.Unreadable, other.Error);
    }

    private FirefoxSessionSource Source() => new(
        new FirefoxProfileCatalog([_root]),
        new FirefoxCookieReader(_folder.PathOf("copies")),
        new FirefoxLauncher(() => @"C:\fixture\firefox.exe", information =>
        {
            _started.Add(information);
            return true;
        }));

    private static void AssertUnavailable(FirefoxLauncher launcher) =>
        Assert.Equal(
            BrowserSessionError.BrowserUnavailable,
            Assert.Throws<BrowserSessionException>(() =>
                launcher.Open("fixture", new Uri("https://claude.ai/login"))).Error);

    private void AddProfile(string path)
    {
        var directory = Path.Combine(_root, path);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "cookies.sqlite"), "not opened while listing");
    }
}
