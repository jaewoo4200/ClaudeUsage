using System.Text;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using static ClaudeUsage.Windows.Tests.GeminiFixture;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Mirrors the manager half of the macOS <c>GeminiRecoveryTests</c>.</summary>
public sealed class GeminiRecoveryTests
{
    private const string ExpiredResponse =
        """
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},
          "errors":[{"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":16}}}]}]
        """;

    private const string MixedExpiredResponse =
        """
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},"errors":[
          {"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":7}}},
          {"path":["viewer","auxiliary","rpcs","lookup"],"extensions":{"status":{"code":16}}}]}]
        """;

    [Fact]
    public void NoConsentWrongConnectionAndWrongAccountNeverReadBrowser() => GeminiUiThread.Run(async () =>
    {
        await AssertNeverReadsAsync(fixture => fixture.Source = null, GeminiUsageError.AuthExpired);
        await AssertNeverReadsAsync(
            fixture => fixture.Session = new GeminiWebSession(OldCookie, 2),
            GeminiUsageError.AuthExpired);
        await AssertNeverReadsAsync(
            fixture => fixture.Session = new GeminiWebSession(OldCookie, 0, fixture.Source!.Id),
            GeminiUsageError.AuthExpired);
        await AssertNeverReadsAsync(fixture => fixture.Session = null, GeminiUsageError.StoredSessionMissing);
    });

    [Fact]
    public void OnlyConfirmedExpiryTriggersRecovery() => GeminiUiThread.Run(async () =>
    {
        foreach (var error in new[]
                 {
                     GeminiUsageError.Network, GeminiUsageError.RateLimited, GeminiUsageError.RequestRejected,
                     GeminiUsageError.ResponseChanged, GeminiUsageError.NoLimits, GeminiUsageError.Keychain,
                 })
        {
            await AssertNeverReadsAsync(fixture => fixture.FetchError = error, error);
        }

        var valid = new GeminiFixture();
        valid.Session = new GeminiWebSession("SID=valid", 2, valid.Source!.Id, valid.Source.ScopeFingerprint);
        Assert.NotNull(await valid.Manager().FetchAsync(() => true));
        Assert.Empty(valid.Reads);
        Assert.Empty(valid.Saves);
    });

    [Fact]
    public void RecoveryRevalidatesExactAccountBeforeNoninteractiveSave() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var source = fixture.Source!;

        var result = await fixture.Manager().FetchAsync(() => true);

        Assert.Equal(24, result?.Usage.PrimaryUtilization);
        Assert.Equal([OldCookie, "SID=fresh"], fixture.Requests.Select(request => request.Cookie));
        Assert.Equal([2, 2], fixture.Requests.Select(request => request.AccountIndex));
        Assert.Equal(source.Store, Assert.Single(fixture.Reads));
        Assert.Equal(
            new GeminiWebSession("SID=fresh", 2, source.Id, source.ScopeFingerprint),
            fixture.Session);
        Assert.False(Assert.Single(fixture.Saves).AllowInteraction);
    });

    [Theory]
    [InlineData(ExpiredResponse)]
    [InlineData(MixedExpiredResponse)]
    public void GraphQLExpiryRecoversThenPollsWithoutManualConnection(string response) => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        fixture.Fetch = session =>
        {
            if (session.Cookie == OldCookie)
            {
                GeminiUsageDecoder.Decode(Encoding.UTF8.GetBytes(response));
                Assert.Fail("The expired response must reach the recovery path.");
            }

            return Task.FromResult(Result(session));
        };
        var manager = fixture.Manager();

        Assert.NotNull(await manager.FetchAsync(() => true));
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.NotNull(await manager.FetchAsync(() => true));

        Assert.Equal([OldCookie, "SID=fresh", "SID=fresh"], fixture.Requests.Select(request => request.Cookie));
        Assert.Single(fixture.Reads);
        Assert.Equal(GeminiRecoveryOutcome.Succeeded, fixture.Attempt?.Outcome);
        Assert.Null(fixture.Source?.LastAttemptAt);
        Assert.False(Assert.Single(fixture.Saves).AllowInteraction);
    });

    [Fact]
    public void EditingStoredScopeCannotRedirectAuthorizedRead() => GeminiUiThread.Run(async () =>
    {
        Func<GeminiRecoverySource, GeminiRecoverySource>[] edits =
        [
            source => source with { DatabasePath = @"C:\other\cookies.sqlite" },
            source => source with { ProfileId = @"C:\other" },
            source => source with { BrowserId = "claudeusage", StoreKind = "webview2" },
            source => source with { AccountIndex = 3 },
        ];
        foreach (var edit in edits)
        {
            var fixture = new GeminiFixture();
            fixture.Source = edit(fixture.Source!);
            Assert.True(fixture.Source.IsValid);
            var manager = fixture.Manager();
            Assert.Null(manager.RecoverySource);

            await AssertFailsAsync(manager, GeminiUsageError.AuthExpired);

            Assert.Empty(fixture.Reads);
            Assert.Null(manager.RecoverySource);
        }
    });

    [Fact]
    public void TheApprovalIsVerifiedByTheFirstReading() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        fixture.Fetch = session => Task.FromResult(Result(session));
        var manager = fixture.Manager();
        Assert.Null(manager.RecoverySource);

        await manager.FetchAsync(() => true);

        Assert.Equal(fixture.Source, manager.RecoverySource);
    });

    [Fact]
    public void FailurePreservesCredentialsAndCooldownSurvivesManagerRestart() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { Read = Denied };
        foreach (var pause in new[] { 0, 60, 839, 1 })
        {
            fixture.Time.Advance(TimeSpan.FromSeconds(pause));
            await AssertFailsAsync(fixture.Manager(), GeminiUsageError.AutomaticReconnectNeedsAction);
            Assert.Equal(pause == 1 ? 2 : 1, fixture.Reads.Count);
        }

        Assert.Empty(fixture.Saves);
        Assert.Equal(OldCookie, fixture.Session?.Cookie);
        Assert.Equal(GeminiRecoveryOutcome.AccessDenied, fixture.Attempt?.Outcome);
    });

    [Fact]
    public void TheCooldownIsWrittenBeforeTheBrowserIsRead() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { CanSaveRecords = false };
        fixture.Read = _ =>
        {
            var written = Assert.Single(fixture.RecordSaves);
            Assert.Equal(Start, written.Source?.LastAttemptAt);
            Assert.Equal(new GeminiRecoveryAttempt(Start, GeminiRecoveryOutcome.Started), written.Attempt);
            return Task.FromResult("SID=fresh");
        };

        Assert.NotNull(await fixture.Manager().FetchAsync(() => true));
    });

    [Fact]
    public void NonRecoveryErrorsAreRecordedWithoutReadingBrowser() => GeminiUiThread.Run(async () =>
    {
        foreach (var error in new[]
                 {
                     GeminiUsageError.KeychainRead, GeminiUsageError.RequestRejected,
                     GeminiUsageError.ResponseChanged, GeminiUsageError.Network, GeminiUsageError.RateLimited,
                 })
        {
            var fixture = new GeminiFixture();
            if (error == GeminiUsageError.KeychainRead)
            {
                fixture.LoadError = error;
            }
            else
            {
                fixture.FetchError = error;
            }

            var manager = fixture.Manager();
            await AssertFailsAsync(manager, error);
            Assert.Equal(
                new GeminiRefreshFailure(Start, error, true, error != GeminiUsageError.KeychainRead),
                fixture.Failure);
            Assert.Null(fixture.Attempt);

            fixture.Time.Advance(TimeSpan.FromMinutes(1));
            await AssertFailsAsync(manager, error);
            Assert.Equal(Start, fixture.Failure?.ObservedAt);
            Assert.Single(fixture.RecordSaves);
            Assert.Empty(fixture.Reads);
        }
    });

    [Fact]
    public void NewFailureEpisodeRecordsAgainAndManualConnectionKeepsEvidence() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { LoadError = GeminiUsageError.KeychainRead };
        var manager = fixture.Manager();
        await AssertFailsAsync(manager, GeminiUsageError.KeychainRead);
        var first = fixture.Failure;
        Assert.Null(manager.RecoverySource);

        fixture.LoadError = null;
        await manager.ConnectAsync("SID=manual", 2, fixture.Source);
        Assert.NotNull(first);
        Assert.Equal(first, manager.RefreshFailure);

        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        fixture.FetchError = GeminiUsageError.RequestRejected;
        await AssertFailsAsync(manager, GeminiUsageError.RequestRejected);
        Assert.Equal(GeminiUsageError.RequestRejected, fixture.Failure?.Error);
        Assert.Equal(fixture.Now, fixture.Failure?.ObservedAt);

        fixture.FetchError = null;
        await manager.FetchAsync(() => true);
        var previous = fixture.Failure;
        Assert.Equal(GeminiUsageError.RequestRejected, previous?.Error);

        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        fixture.FetchError = GeminiUsageError.RequestRejected;
        await AssertFailsAsync(manager, GeminiUsageError.RequestRejected);
        Assert.Equal(fixture.Now, fixture.Failure?.ObservedAt);
        Assert.NotEqual(previous, fixture.Failure);

        Assert.True(manager.Disconnect());
        Assert.True(fixture.Current.IsEmpty);
    });

    [Fact]
    public void UnverifiedScopeIsRecordedButCannotAuthorizeRecovery() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { Session = new GeminiWebSession(OldCookie, 2) };

        await AssertFailsAsync(fixture.Manager(), GeminiUsageError.AuthExpired);

        Assert.Equal(new GeminiRefreshFailure(Start, GeminiUsageError.AuthExpired, true, false), fixture.Failure);
        Assert.Empty(fixture.Reads);
    });

    [Fact]
    public void MissingSessionIsALossOnlyWhenAnApprovalIsStored() => GeminiUiThread.Run(async () =>
    {
        var lost = new GeminiFixture { Session = null };
        await AssertFailsAsync(lost.Manager(), GeminiUsageError.StoredSessionMissing);
        Assert.Equal(
            new GeminiRefreshFailure(Start, GeminiUsageError.StoredSessionMissing, true, false),
            lost.Failure);

        var never = new GeminiFixture { Session = null, Source = null };
        Assert.Null(await never.Manager().FetchAsync(() => true));
        Assert.Null(never.Failure);
    });

    [Fact]
    public void ManualReconnectRetainsLastAutomaticFailureForSameScope() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { Read = Denied };
        var manager = fixture.Manager();
        await AssertFailsAsync(manager, GeminiUsageError.AutomaticReconnectNeedsAction);
        var attempt = fixture.Attempt;
        Assert.NotNull(attempt);

        await manager.ConnectAsync("SID=manual", 2, fixture.Source);
        Assert.Equal(attempt, manager.RecoveryAttempt);
        Assert.Null(fixture.Source?.LastAttemptAt);

        await manager.ConnectAsync("SID=manual", 0, null);
        Assert.Null(fixture.Attempt);
        Assert.Null(fixture.Failure);
    });

    [Fact]
    public void ConnectingAnotherAccountOfTheSameStoreDropsTheDiagnostics() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { Read = Denied };
        var manager = fixture.Manager();
        await AssertFailsAsync(manager, GeminiUsageError.AutomaticReconnectNeedsAction);
        var otherAccount = GeminiRecoverySource.Create(Store, 0, true, fixture.Now);

        await manager.ConnectAsync("SID=manual", 0, otherAccount);

        Assert.Equal(new GeminiConnectionRecords(otherAccount, null, null), fixture.Current);
    });

    [Fact]
    public void SuccessfulRecoveryDoesNotBlockAnotherExpiryWithinFifteenMinutes() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        for (var round = 0; round < 3; round++)
        {
            var expired = fixture.Session!.Cookie;
            var fresh = $"SID=fresh-{round}";
            fixture.Fetch = session => session.Cookie == expired
                ? throw new GeminiUsageException(GeminiUsageError.AuthExpired)
                : Task.FromResult(Result(session));
            fixture.Read = _ => Task.FromResult(fresh);
            var started = 0;

            await fixture.Manager().FetchAsync(() => true, () => started++);

            Assert.Equal(1, started);
            Assert.Null(fixture.Source?.LastAttemptAt);
            fixture.Time.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(3, fixture.Reads.Count);
        Assert.Equal(3, fixture.Saves.Count);
    });

    [Fact]
    public void HealthySavedSessionClearsLegacyOrFailedAttemptCooldown() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var expiring = fixture.Fetch;
        fixture.Source = fixture.Source! with { LastAttemptAt = fixture.Now };
        fixture.Fetch = session => Task.FromResult(Result(session));

        await fixture.Manager().FetchAsync(() => true);
        Assert.Null(fixture.Source?.LastAttemptAt);
        Assert.Empty(fixture.Reads);

        fixture.Fetch = expiring;
        await fixture.Manager().FetchAsync(() => true);
        Assert.Single(fixture.Reads);
    });

    [Fact]
    public void FailedSaveRetainsCooldownAndDoesNotAnnounceAnotherRecovery() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { CanSave = false };
        var started = 0;
        await AssertFailsAsync(fixture.Manager(), GeminiUsageError.Keychain, () => started++);
        Assert.Equal(fixture.Now, fixture.Source?.LastAttemptAt);
        Assert.Equal(GeminiRecoveryOutcome.Keychain, fixture.Attempt?.Outcome);

        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        await AssertFailsAsync(
            fixture.Manager(),
            GeminiUsageError.AutomaticReconnectNeedsAction,
            () => started++);

        Assert.Equal(1, started);
        Assert.Single(fixture.Reads);
        Assert.Equal(OldCookie, fixture.Session?.Cookie);
    });

    [Fact]
    public void ARotatedCookieIsSavedAndAFailureToDoSoIsReported() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var rotated = new GeminiWebSession(
            "SID=rotated", 2, fixture.Session!.RecoveryId, fixture.Session.RecoveryScope);
        fixture.Fetch = _ => Task.FromResult(Result(rotated));

        await fixture.Manager().FetchAsync(() => true);
        Assert.Equal(rotated, fixture.Session);
        Assert.False(Assert.Single(fixture.Saves).AllowInteraction);
        await fixture.Manager().FetchAsync(() => true);
        Assert.Single(fixture.Saves);

        fixture.CanSave = false;
        fixture.Fetch = _ => Task.FromResult(Result(new GeminiWebSession("SID=again", 2)));
        await AssertFailsAsync(fixture.Manager(), GeminiUsageError.Keychain);
    });

    [Theory]
    [InlineData(GeminiUsageError.AuthExpired, GeminiRecoveryOutcome.AuthRejected, false)]
    [InlineData(GeminiUsageError.RequestRejected, GeminiRecoveryOutcome.RequestRejected, false)]
    [InlineData(GeminiUsageError.ResponseChanged, GeminiRecoveryOutcome.ResponseChanged, false)]
    [InlineData(GeminiUsageError.NoLimits, GeminiRecoveryOutcome.NoLimits, false)]
    [InlineData(GeminiUsageError.InvalidCookie, GeminiRecoveryOutcome.ReadFailed, false)]
    [InlineData(GeminiUsageError.Network, GeminiRecoveryOutcome.Network, true)]
    [InlineData(GeminiUsageError.RateLimited, GeminiRecoveryOutcome.RateLimited, true)]
    public void FailedRevalidationDoesNotSaveImportedCookie(
        GeminiUsageError error,
        GeminiRecoveryOutcome outcome,
        bool isReportedAsItIs) => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        fixture.Fetch = session => throw new GeminiUsageException(
            session.Cookie == OldCookie ? GeminiUsageError.AuthExpired : error);

        await AssertFailsAsync(
            fixture.Manager(),
            isReportedAsItIs ? error : GeminiUsageError.AutomaticReconnectNeedsAction);

        Assert.Empty(fixture.Saves);
        Assert.Equal(OldCookie, fixture.Session?.Cookie);
        Assert.Equal(outcome, fixture.Attempt?.Outcome);
        Assert.Equal(fixture.Now, fixture.Source?.LastAttemptAt);
    });

    [Theory]
    [InlineData(BrowserSessionError.AccessDenied, GeminiRecoveryOutcome.AccessDenied)]
    [InlineData(BrowserSessionError.NoSession, GeminiRecoveryOutcome.NoSession)]
    [InlineData(BrowserSessionError.Ambiguous, GeminiRecoveryOutcome.ReadFailed)]
    [InlineData(BrowserSessionError.Unreadable, GeminiRecoveryOutcome.ReadFailed)]
    [InlineData(BrowserSessionError.BrowserUnavailable, GeminiRecoveryOutcome.ReadFailed)]
    [InlineData(null, GeminiRecoveryOutcome.ReadFailed)]
    public void AFailedReadNeedsTheUserAndKeepsOnlyItsKind(
        BrowserSessionError? error,
        GeminiRecoveryOutcome outcome) => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture
        {
            Read = _ => throw (error is { } known
                ? new BrowserSessionException(known)
                : new TimeoutException("something else took too long")),
        };

        await AssertFailsAsync(fixture.Manager(), GeminiUsageError.AutomaticReconnectNeedsAction);

        Assert.Equal(new GeminiRecoveryAttempt(Start, outcome), fixture.Attempt);
    });

    [Fact]
    public void ManualConnectionOnlyPersistsOptInAfterSuccessfulValidation() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { CanSave = false };
        var manager = fixture.Manager();
        var oldSource = fixture.Source;
        var failure = await Assert.ThrowsAsync<GeminiUsageException>(
            () => manager.ConnectAsync("SID=manual", 2, null));
        Assert.Equal(GeminiUsageError.Keychain, failure.Error);
        Assert.Equal(oldSource, fixture.Source);

        fixture.CanSave = true;
        await manager.ConnectAsync("SID=manual", 2, null);
        Assert.Null(fixture.Source);
        Assert.Null(fixture.Session?.RecoveryId);
        Assert.True(fixture.Saves[^1].AllowInteraction);

        var selected = GeminiRecoverySource.Create(Store, 2, true, fixture.Now);
        await manager.ConnectAsync("SID=connected", 2, selected);
        Assert.Equal(selected, fixture.Source);
        Assert.Equal(selected, manager.RecoverySource);
        Assert.Equal(selected.Id, fixture.Session?.RecoveryId);
        Assert.Equal(selected.ScopeFingerprint, fixture.Session?.RecoveryScope);
    });

    [Fact]
    public void AnApprovalForAnotherAccountOrStoreCannotBeConnected() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var manager = fixture.Manager();
        foreach (var source in new[] { fixture.Source!, fixture.Source! with { ConsentVersion = 2, AccountIndex = 0 } })
        {
            var failure = await Assert.ThrowsAsync<BrowserSessionException>(
                () => manager.ConnectAsync("SID=manual", 0, source));
            Assert.Equal(BrowserSessionError.BrowserUnavailable, failure.Error);
        }

        Assert.Empty(fixture.Requests);
        Assert.Equal(OldCookie, fixture.Session?.Cookie);
    });

    [Fact]
    public void RevocationCancelsPendingReadAndLateCookieCannotRestoreConsent() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var gate = new GeminiGate();
        CancellationToken reading = default;
        fixture.Read = token =>
        {
            reading = token;
            return gate.HoldAsync("SID=late");
        };
        var manager = fixture.Manager();
        var fetch = manager.FetchAsync(() => true);
        await gate.Started;

        Assert.True(manager.DisableRecovery());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);
        Assert.True(reading.IsCancellationRequested);
        gate.Release();
        await Task.Delay(20);

        Assert.Null(fixture.Source);
        Assert.Null(fixture.Attempt);
        Assert.Empty(fixture.Saves);
        Assert.Equal(OldCookie, fixture.Session?.Cookie);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisconnectOrNewConnectionWinsOverLateRevalidation(bool reconnects) => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var gate = new GeminiGate();
        fixture.Fetch = session => session.Cookie switch
        {
            OldCookie => throw new GeminiUsageException(GeminiUsageError.AuthExpired),
            "SID=fresh" => gate.HoldAsync(Result(session)),
            _ => Task.FromResult(Result(session)),
        };
        var manager = fixture.Manager();
        var fetch = manager.FetchAsync(() => true);
        await gate.Started;

        if (reconnects)
        {
            await manager.ConnectAsync("SID=new-connection", 0, null);
        }
        else
        {
            Assert.True(manager.Disconnect());
        }

        gate.Release();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);

        Assert.True(fixture.Current.IsEmpty);
        Assert.Equal(reconnects ? "SID=new-connection" : null, fixture.Session?.Cookie);
    });

    [Fact]
    public void ALateHealthyAnswerCannotRestoreADisconnectedSession() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var gate = new GeminiGate();
        fixture.Fetch = _ => gate.HoldAsync(Result(new GeminiWebSession("SID=rotated", 2)));
        var manager = fixture.Manager();
        var fetch = manager.FetchAsync(() => true);
        await gate.Started;

        Assert.True(manager.Disconnect());
        gate.Release();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);

        Assert.Null(fixture.Session);
        Assert.Empty(fixture.Saves);
        Assert.True(fixture.Current.IsEmpty);
    });

    [Fact]
    public void HiddenProviderDoesNotReadAndHidingDuringImportDiscardsResult() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var manager = fixture.Manager();
        Assert.Null(await manager.FetchAsync(() => false));
        Assert.Empty(fixture.Requests);

        var gate = new GeminiGate();
        fixture.Read = _ => gate.HoldAsync("SID=late");
        var isEnabled = true;
        var fetch = manager.FetchAsync(() => isEnabled);
        await gate.Started;
        isEnabled = false;
        gate.Release();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);

        Assert.Single(fixture.Requests);
        Assert.Empty(fixture.Saves);
        Assert.Equal(GeminiRecoveryOutcome.Cancelled, fixture.Attempt?.Outcome);
    });

    [Fact]
    public void OnlyOneFetchRunsAtATime() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var gate = new GeminiGate();
        fixture.Fetch = session => gate.HoldAsync(Result(session));
        var manager = fixture.Manager();
        var first = manager.FetchAsync(() => true);
        await gate.Started;
        Assert.True(manager.IsFetching);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.FetchAsync(() => true));
        gate.Release();
        Assert.NotNull(await first);

        Assert.False(manager.IsFetching);
        Assert.Single(fixture.Requests);
    });

    [Fact]
    public void ReadTimeoutDoesNotBlockPollingOrStartOverlappingNativeReads() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture();
        var gate = new GeminiGate();
        CancellationToken reading = default;
        fixture.Read = token =>
        {
            reading = token;
            return gate.HoldAsync("SID=late");
        };
        var manager = fixture.Manager();
        var slow = manager.FetchAsync(() => true);
        await gate.Started;
        fixture.Time.Advance(TimeSpan.FromSeconds(9.9));
        await Task.Delay(20);
        Assert.False(slow.IsCompleted);
        fixture.Time.Advance(TimeSpan.FromSeconds(0.1));
        await AssertFailsAsync(slow, GeminiUsageError.AutomaticReconnectNeedsAction);
        Assert.Equal(GeminiRecoveryOutcome.TimedOut, fixture.Attempt?.Outcome);
        Assert.True(reading.IsCancellationRequested);

        fixture.Time.Advance(TimeSpan.FromSeconds(901));
        await AssertFailsAsync(manager, GeminiUsageError.AutomaticReconnectNeedsAction);
        Assert.Single(fixture.Reads);
        Assert.Equal(GeminiRecoveryOutcome.ReaderBusy, fixture.Attempt?.Outcome);

        gate.Release();
        await Task.Delay(20);
        Assert.Empty(fixture.Saves);

        fixture.Time.Advance(TimeSpan.FromSeconds(901));
        await manager.FetchAsync(() => true);
        Assert.Equal(2, fixture.Reads.Count);
        Assert.Equal("SID=late", fixture.Session?.Cookie);
    });

    [Fact]
    public void TheSignInWindowHasMoreTimeThanAFile()
    {
        var file = GeminiRecoverySource.Create(Store, 0, true, Start);
        var window = GeminiRecoverySource.Create(
            new BrowserSessionStore("claudeusage", "gemini", "webview2", "Window", @"C:\fixture\WebView2"),
            0,
            true,
            Start);

        Assert.Equal(TimeSpan.FromSeconds(10), GeminiSessionReader.TimeoutOf(file));
        Assert.Equal(TimeSpan.FromSeconds(30), GeminiSessionReader.TimeoutOf(window));
    }

    [Fact]
    public void RevocationPersistsEvenIfKeychainDeletionFails() => GeminiUiThread.Run(async () =>
    {
        var fixture = new GeminiFixture { CanClear = false };

        Assert.False(fixture.Manager().Disconnect());

        Assert.Null(fixture.Source);
        Assert.NotNull(fixture.Session);
        await AssertFailsAsync(fixture.Manager(), GeminiUsageError.AuthExpired);
        Assert.Empty(fixture.Reads);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnApprovalThatCannotBeRemovedIsCutOffFromTheSession(bool disconnects)
    {
        var fixture = new GeminiFixture { CanSaveRecords = false, CanClear = false };
        var manager = fixture.Manager();

        var isDone = disconnects ? manager.Disconnect() : manager.DisableRecovery();

        Assert.Equal(!disconnects, isDone);
        Assert.Equal(new GeminiWebSession(OldCookie, 2), fixture.Session);
        Assert.Null(manager.RecoverySource);
    }

    [Fact]
    public void AnApprovalThatCannotBeRemovedAnywhereIsReported()
    {
        var unwritable = new GeminiFixture { CanSaveRecords = false, CanSave = false };
        var unreadable = new GeminiFixture { CanSaveRecords = false, LoadError = GeminiUsageError.KeychainRead };

        Assert.False(unwritable.Manager().DisableRecovery());
        Assert.False(unreadable.Manager().DisableRecovery());
    }

    private static Task<string> Denied(CancellationToken cancellationToken) =>
        throw new BrowserSessionException(BrowserSessionError.AccessDenied);

    private static async Task AssertNeverReadsAsync(Action<GeminiFixture> arrange, GeminiUsageError expected)
    {
        var fixture = new GeminiFixture();
        arrange(fixture);

        await AssertFailsAsync(fixture.Manager(), expected);

        Assert.Empty(fixture.Reads);
        Assert.Empty(fixture.Saves);
    }

    private static Task AssertFailsAsync(
        GeminiConnectionManager manager,
        GeminiUsageError expected,
        Action? onRecoveryStarted = null) =>
        AssertFailsAsync(manager.FetchAsync(() => true, onRecoveryStarted), expected);

    private static async Task AssertFailsAsync(Task fetch, GeminiUsageError expected)
    {
        var exception = await Assert.ThrowsAsync<GeminiUsageException>(() => fetch);
        Assert.Equal(expected, exception.Error);
    }
}
