using System.IO;
using System.Security.Cryptography;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class FirefoxCookieReaderTests : IDisposable
{
    private static readonly BrowserSessionScope Claude =
        BrowserSessionScope.For(BrowserSessionProvider.Claude);

    private static readonly BrowserSessionScope Gemini =
        BrowserSessionScope.For(BrowserSessionProvider.Gemini);

    private readonly TemporaryFolder _folder = new();
    private readonly string _database;
    private readonly string _copyRoot;

    public FirefoxCookieReaderTests()
    {
        // A name outside ASCII proves that the path reaches SQLite as UTF-8.
        var profile = _folder.PathOf("프로필");
        Directory.CreateDirectory(profile);
        _database = Path.Combine(profile, "cookies.sqlite");
        _copyRoot = _folder.PathOf("복사본");
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task OnlyNamedCookiesOfTheServiceLeaveTheDatabase()
    {
        using (var database = new FirefoxFixtureDatabase(_database))
        {
            database.Insert(".claude.ai", "sessionKey", "fixture-session");
            database.Insert("claude.ai", "lastActiveOrg", "fixture-org", path: "/", isSecure: false);
            database.Insert("claude.ai", "analytics", "discard");
            database.Insert("evil.claude.ai", "sessionKey", "foreign");
            database.Insert("notclaude.ai", "sessionKey", "foreign");
            database.Insert(".google.com", "SID", "other-service");
        }

        var records = await ReadAsync(Claude);

        Assert.Equal(2, records.Count);
        var session = records.Single(record => record.Name == "sessionKey");
        Assert.Equal((".claude.ai", "/", "fixture-session"), (session.Domain, session.Path, session.Value));
        Assert.False(session.IsHostOnly);
        Assert.True(session.IsSecure);
        var organization = records.Single(record => record.Name == "lastActiveOrg");
        Assert.True(organization.IsHostOnly);
        Assert.False(organization.IsSecure);
    }

    [Theory]
    [InlineData("^userContextId=2")]
    [InlineData("^partitionKey=%28https%2Cexample.com%29")]
    [InlineData("^privateBrowsingId=1")]
    public async Task ContainerAndPartitionedCookiesAreNotRead(string originAttributes)
    {
        using (var database = new FirefoxFixtureDatabase(_database))
        {
            database.Insert(".google.com", "SID", "default");
            database.Insert(".google.com", "SID", "container", originAttributes: originAttributes);
        }

        Assert.Equal("default", Assert.Single(await ReadAsync(Gemini)).Value);
    }

    [Fact]
    public async Task ExpiryIsReadInSecondsAndInMilliseconds()
    {
        using (var database = new FirefoxFixtureDatabase(_database))
        {
            database.Insert(".google.com", "SID", "seconds", expiry: 1_800_000_000);
            database.Insert(".google.com", "HSID", "milliseconds", expiry: 1_800_000_000_000);
            database.Insert(".google.com", "SSID", "past", expiry: -5);
            database.Insert(".google.com", "APISID", "far", expiry: long.MaxValue);
        }

        var expiry = (await ReadAsync(Gemini)).ToDictionary(record => record.Name, record => record.Expires);

        var expected = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        Assert.Equal(expected, expiry["SID"]);
        Assert.Equal(expected, expiry["HSID"]);
        Assert.Equal(DateTimeOffset.UnixEpoch, expiry["SSID"]);
        Assert.Equal(9999, expiry["APISID"]!.Value.Year);
    }

    [Fact]
    public async Task ARowThatIsOnlyInTheWriteAheadLogIsReadWhileFirefoxRuns()
    {
        using var database = new FirefoxFixtureDatabase(_database, writeAheadLog: true);
        database.Checkpoint();
        database.Insert(".google.com", "SID", "only-in-log");
        Assert.True(new FileInfo(_database + "-wal").Length > 0);

        Assert.Equal("only-in-log", Assert.Single(await ReadAsync(Gemini)).Value);
    }

    [Fact]
    public async Task ReadingChangesNothingBesideTheOriginal()
    {
        using (var database = new FirefoxFixtureDatabase(_database))
        {
            database.Insert(".google.com", "SID", "fixture");
        }

        var before = Snapshot();
        await ReadAsync(Gemini);

        Assert.Equal(before, Snapshot());
        AssertNoCopyIsLeft();
    }

    [Fact]
    public async Task ADamagedDatabaseIsUnreadableAndItsCopyIsDeleted()
    {
        await File.WriteAllTextAsync(_database, "This is not a database. " + new string('x', 8192));

        Assert.Equal(BrowserSessionError.Unreadable, await FailureAsync());
        AssertNoCopyIsLeft();
    }

    [Fact]
    public async Task AnUnknownLayoutIsUnreadable()
    {
        await File.WriteAllBytesAsync(_database, []);

        Assert.Equal(BrowserSessionError.Unreadable, await FailureAsync());
        AssertNoCopyIsLeft();
    }

    [Fact]
    public async Task AMissingDatabaseMeansThereIsNoSession()
    {
        Assert.Equal(BrowserSessionError.NoSession, await FailureAsync());
        AssertNoCopyIsLeft();
    }

    [Fact]
    public async Task ALockedDatabaseIsReportedAsRefusedAccess()
    {
        await File.WriteAllTextAsync(_database, "locked");
        await using var locked = new FileStream(_database, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Equal(BrowserSessionError.AccessDenied, await FailureAsync());
        AssertNoCopyIsLeft();
    }

    [Fact]
    public async Task ACancelledReadLeavesNoCopy()
    {
        using (var database = new FirefoxFixtureDatabase(_database))
        {
            database.Insert(".google.com", "SID", "fixture");
        }

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new FirefoxCookieReader(_copyRoot).ReadAsync(_database, Gemini, cancellation.Token));
        AssertNoCopyIsLeft();
    }

    [Fact]
    public async Task CopiesLeftByACrashAreSweptAndOtherFoldersStay()
    {
        var leftover = Path.Combine(_copyRoot, "firefox-crashed");
        var other = Path.Combine(_copyRoot, "something-else");
        Directory.CreateDirectory(leftover);
        Directory.CreateDirectory(other);
        await File.WriteAllTextAsync(Path.Combine(leftover, "cookies.sqlite"), "invented");

        await new FirefoxCookieReader(_copyRoot).SweepAsync();

        Assert.False(Directory.Exists(leftover));
        Assert.True(Directory.Exists(other));
    }

    [Fact]
    public async Task SweepingBeforeAnyReadDoesNothing()
    {
        await new FirefoxCookieReader(_copyRoot).SweepAsync();

        Assert.False(Directory.Exists(_copyRoot));
    }

    private Task<IReadOnlyList<BrowserCookieRecord>> ReadAsync(BrowserSessionScope scope) =>
        new FirefoxCookieReader(_copyRoot).ReadAsync(_database, scope, CancellationToken.None);

    private async Task<BrowserSessionError> FailureAsync() =>
        (await Assert.ThrowsAsync<BrowserSessionException>(() => ReadAsync(Gemini))).Error;

    private void AssertNoCopyIsLeft() =>
        Assert.True(!Directory.Exists(_copyRoot) || !Directory.EnumerateFileSystemEntries(_copyRoot).Any());

    private string[] Snapshot() =>
    [
        .. Directory.GetFiles(Path.GetDirectoryName(_database)!).Order(StringComparer.Ordinal).Select(path =>
            $"{Path.GetFileName(path)} {File.GetLastWriteTimeUtc(path):O} "
            + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))),
    ];
}
