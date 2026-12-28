using System.Text.Json;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class GeminiRecoverySourceTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private static readonly BrowserSessionStore Store = new(
        "firefox",
        @"C:\fixture\Profiles\work",
        "firefox",
        "Firefox Work",
        @"C:\fixture\Profiles\work\database.sqlite");

    [Fact]
    public void ASourceNeedsConsentAndOneConcreteLocalStore()
    {
        AssertFails(BrowserSessionError.ConsentRequired, Store, hasConsent: false);
        AssertFails(BrowserSessionError.BrowserUnavailable, Store, accountIndex: 10);
        AssertFails(BrowserSessionError.BrowserUnavailable, Store, accountIndex: -1);
        AssertFails(BrowserSessionError.BrowserUnavailable, Store with { BrowserId = "chrome" });
        AssertFails(BrowserSessionError.BrowserUnavailable, Store with { StoreKind = "webview2" });
        AssertFails(BrowserSessionError.BrowserUnavailable, Store with { ProfileId = "" });
        foreach (var path in new[]
                 {
                     "", "database.sqlite", @"C:database.sqlite", @"\\server\share\database.sqlite",
                     "//server/share/database.sqlite", @"\\?\C:\database.sqlite", @"\\.\C:\database.sqlite",
                 })
        {
            AssertFails(BrowserSessionError.BrowserUnavailable, Store with { DatabasePath = path });
        }
    }

    [Fact]
    public void BothSupportedStoresAreAccepted()
    {
        var firefox = GeminiRecoverySource.Create(
            Store with { DatabasePath = @"C:\fixture\other\..\Profiles\work\database.sqlite" }, 2, true, Now);
        var signInWindow = GeminiRecoverySource.Create(
            new BrowserSessionStore("claudeusage", "gemini", "webview2", "Window", @"C:\fixture\WebView2\gemini"),
            0,
            true,
            Now);

        Assert.True(firefox.IsValid);
        Assert.Equal(Store.DatabasePath, firefox.DatabasePath);
        Assert.Equal(1, firefox.ConsentVersion);
        Assert.Equal(Now, firefox.ApprovedAt);
        Assert.Null(firefox.LastAttemptAt);
        Assert.True(signInWindow.IsValid);
    }

    [Fact]
    public void MatchingComparesTheStoreAndAccountButNotTheLabel()
    {
        var source = GeminiRecoverySource.Create(Store, 2, true, Now);

        Assert.True(source.Matches(Store with { Label = "Renamed" }, 2));
        Assert.True(source.Matches(Store with { DatabasePath = @"c:\FIXTURE\Profiles\.\work\database.sqlite" }, 2));
        Assert.False(source.Matches(Store, 1));
        Assert.False(source.Matches(null, 2));
        Assert.False(source.Matches(Store with { ProfileId = "other" }, 2));
        Assert.False(source.Matches(Store with { StoreKind = "webview2" }, 2));
        Assert.False(source.Matches(Store with { DatabasePath = @"C:\other\database.sqlite" }, 2));
        Assert.False((source with { ConsentVersion = 2 }).Matches(Store, 2));
    }

    [Fact]
    public void TheFingerprintCoversTheScopeAndNothingElse()
    {
        var source = new GeminiRecoverySource(
            Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"),
            1,
            Now,
            "firefox",
            @"C:\fixture\작업",
            "firefox",
            @"C:\fixture\작업\database.sqlite",
            "Firefox",
            2);

        // Written down so that a change of the text behind it cannot quietly end every approval.
        Assert.Equal(
            "4cc52bb2fb01320319157630097c54409d39876a2250aef74e391bc45e1c2c36",
            source.ScopeFingerprint);
        Assert.Equal(
            source.ScopeFingerprint,
            (source with { Label = "x", ApprovedAt = Now.AddDays(1), LastAttemptAt = Now }).ScopeFingerprint);
        GeminiRecoverySource[] others =
        [
            source with { Id = Guid.NewGuid() },
            source with { ConsentVersion = 2 },
            source with { BrowserId = "claudeusage" },
            source with { ProfileId = "other" },
            source with { StoreKind = "webview2" },
            source with { DatabasePath = @"C:\fixture\other.sqlite" },
            source with { AccountIndex = 3 },
        ];
        Assert.All(others, other => Assert.NotEqual(source.ScopeFingerprint, other.ScopeFingerprint));
    }

    [Fact]
    public void ConsentPersistenceContainsOnlyExactSourceMetadataAndCanBeRevoked()
    {
        var source = GeminiRecoverySource.Create(Store, 2, true, Now) with { LastAttemptAt = Now.AddMinutes(1) };

        var json = new GeminiConnectionRecords(source, null, null).ToJson();
        var restored = GeminiConnectionRecords.FromJson(json).Source;

        Assert.Equal(source, restored);
        Assert.Equal(source.ScopeFingerprint, restored?.ScopeFingerprint);
        Assert.Equal(source.Store, restored?.Store);
        Assert.DoesNotContain("cookie", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            [
                "accountIndex", "approvedAt", "browserID", "consentVersion", "databasePath", "id", "label",
                "lastAttemptAt", "profileID", "storeKind",
            ],
            KeysOf(json, "gemini.automaticReconnect.v1"));
        Assert.True(GeminiConnectionRecords.FromJson(GeminiConnectionRecords.Empty.ToJson()).IsEmpty);
    }

    [Fact]
    public void RecoveryDiagnosticsPersistOnlyTimeAndAllowlistedOutcome()
    {
        var attempt = new GeminiRecoveryAttempt(Now, GeminiRecoveryOutcome.AccessDenied);

        var json = new GeminiConnectionRecords(null, attempt, null).ToJson();

        Assert.Equal(attempt, GeminiConnectionRecords.FromJson(json).Attempt);
        Assert.Equal(["outcome", "startedAt"], KeysOf(json, "gemini.recoveryAttempt.v1"));
        Assert.Contains("\"accessDenied\"", json);
    }

    [Fact]
    public void RefreshDiagnosticsHaveNoRawErrorOrIdentityFields()
    {
        var failure = new GeminiRefreshFailure(Now, GeminiUsageError.RequestRejected, true, true);

        var json = new GeminiConnectionRecords(null, null, failure).ToJson();

        Assert.Equal(failure, GeminiConnectionRecords.FromJson(json).Failure);
        Assert.Equal(
            ["error", "observedAt", "recoveryConfigured", "recoveryScopeVerified"],
            KeysOf(json, "gemini.refreshFailure.v1"));
        Assert.Contains("\"requestRejected\"", json);
    }

    [Fact]
    public void AnUnreadableRecordIsAbsentAndLeavesTheOthersAlone()
    {
        var source = GeminiRecoverySource.Create(Store, 2, true, Now);
        var attempt = new GeminiRecoveryAttempt(Now, GeminiRecoveryOutcome.Started);
        var json = new GeminiConnectionRecords(source, attempt, null).ToJson();

        Assert.Equal(
            new GeminiConnectionRecords(source, null, null),
            GeminiConnectionRecords.FromJson(json.Replace("\"started\"", "\"exploded\"")));
        Assert.Equal(
            new GeminiConnectionRecords(null, attempt, null),
            GeminiConnectionRecords.FromJson(json.Replace("\"consentVersion\": 1", "\"consentVersion\": 2")));
        Assert.Equal(
            new GeminiConnectionRecords(null, attempt, null),
            GeminiConnectionRecords.FromJson(json.Replace("\"profileID\"", "\"renamed\"")));
        foreach (var damaged in new[] { "", "[]", "null", "{", "7" })
        {
            Assert.True(GeminiConnectionRecords.FromJson(damaged).IsEmpty);
        }
    }

    private static void AssertFails(
        BrowserSessionError expected,
        BrowserSessionStore store,
        int accountIndex = 2,
        bool hasConsent = true)
    {
        var exception = Assert.Throws<BrowserSessionException>(
            () => GeminiRecoverySource.Create(store, accountIndex, hasConsent, Now));
        Assert.Equal(expected, exception.Error);
    }

    private static IEnumerable<string> KeysOf(string json, string record)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty(record)
            .EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
