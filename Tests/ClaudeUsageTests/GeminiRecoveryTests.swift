import XCTest
import SweetCookieKit
@testable import ClaudeUsage

@MainActor
final class GeminiRecoveryTests: XCTestCase {
    private static let store = BrowserCookieStore(browser: .chrome,
        profile: .init(id: "/fixture/Profile 2", name: "Work"), kind: .network,
        label: "Chrome Work (Network)", databaseURL: URL(fileURLWithPath: "/fixture/Profile 2/Network/Cookies"))

    @MainActor private final class Fixture {
        var session: GeminiWebSession?
        var source: GeminiRecoverySource?
        var now = Date(timeIntervalSince1970: 1_800_000_000)
        var requests: [GeminiWebSession] = []
        var reads: [GeminiRecoverySource] = []
        var saves: [(GeminiWebSession, Bool)] = []
        var savingSucceeds = true
        var clearingSucceeds = true
        var fetchError: GeminiUsageError?
        var readError: BrowserConnectionError?
        var fetchOverride: ((GeminiWebSession) async throws -> GeminiUsageFetch)?
        var readOverride: ((GeminiRecoverySource) async throws -> String)?
        var readTimeout: UInt64 = 10_000_000_000
        var loadError: GeminiUsageError?
        var attempt: GeminiRecoveryAttempt?
        var failure: GeminiRefreshFailure?
        var failureWrites = 0

        init() throws {
            source = try GeminiRecoverySource(store: GeminiRecoveryTests.store, accountIndex: 2, consent: true, now: now)
            session = try GeminiWebSession(cookie: "SID=old", accountIndex: 2,
                                           recoveryID: source?.id, recoveryScope: source?.scopeFingerprint)
        }

        func result(_ session: GeminiWebSession) -> GeminiUsageFetch {
            .init(usage: .init(fiveHour: .init(utilization: 24, resetsAt: nil), weekly: nil, subscriptionTier: "TIER1"),
                  session: session)
        }

        func manager() -> GeminiConnectionManager {
            GeminiConnectionManager(dependencies: .init(
                load: {
                    if let error = self.loadError { throw error }
                    return self.session
                },
                save: { session, interactive in
                    self.saves.append((session, interactive))
                    guard self.savingSucceeds else { return false }
                    self.session = session
                    return true
                },
                clear: {
                    guard self.clearingSucceeds else { return false }
                    self.session = nil
                    return true
                },
                loadSource: { self.source }, saveSource: { self.source = $0 },
                fetch: { session in
                    self.requests.append(session)
                    if let action = self.fetchOverride { return try await action(session) }
                    if let error = self.fetchError { throw error }
                    if session.cookie == "SID=old" { throw GeminiUsageError.authExpired }
                    return self.result(session)
                },
                read: { source in
                    self.reads.append(source)
                    if let action = self.readOverride { return try await action(source) }
                    if let error = self.readError { throw error }
                    return "SID=fresh"
                }, now: { self.now }, readTimeoutNanoseconds: readTimeout,
                loadAttempt: { self.attempt }, saveAttempt: { self.attempt = $0 },
                loadFailure: { self.failure }, saveFailure: { self.failure = $0; self.failureWrites += 1 }))
        }
    }

    @MainActor private final class Gate {
        private var continuation: CheckedContinuation<Void, Never>?
        private var open = false
        func wait() async {
            if open { return }
            await withCheckedContinuation { continuation = $0 }
        }
        func release() { open = true; continuation?.resume(); continuation = nil }
    }

    func testLegacySessionsDecodeWithoutGrantingRecovery() throws {
        let old = Data("{\"cookie\":\"SID=legacy\",\"accountIndex\":0}".utf8)
        let session = try JSONDecoder().decode(GeminiWebSession.self, from: old)
        XCTAssertNil(session.recoveryID)
        XCTAssertNil(session.recoveryScope)
        XCTAssertThrowsError(try GeminiRecoverySource(store: Self.store, accountIndex: 0, consent: false))
    }

    func testConsentPersistenceContainsOnlyExactSourceMetadataAndCanBeRevoked() throws {
        let name = UUID().uuidString
        let defaults = try XCTUnwrap(UserDefaults(suiteName: name))
        defer { defaults.removePersistentDomain(forName: name) }
        let preferences = GeminiRecoveryPreferences(defaults: defaults)
        XCTAssertNil(preferences.load())
        let source = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        preferences.save(source)
        let restored = try XCTUnwrap(preferences.load())
        XCTAssertEqual(restored, source)
        XCTAssertEqual(restored.store?.databaseURL, Self.store.databaseURL)
        XCTAssertEqual(restored.store?.profile.id, Self.store.profile.id)
        XCTAssertEqual(restored.store?.kind, .network)
        XCTAssertEqual(restored.store?.browser, .chrome)
        XCTAssertFalse(String(decoding: try JSONEncoder().encode(source), as: UTF8.self).contains("cookie"))
        preferences.save(nil)
        XCTAssertNil(preferences.load())
    }

    func testNoConsentWrongConnectionAndWrongAccountNeverReadBrowser() async throws {
        for mode in 0..<4 {
            let fixture = try Fixture()
            if mode == 0 { fixture.source = nil }
            if mode == 1 { fixture.session = try .init(cookie: "SID=old", accountIndex: 2) }
            if mode == 2 { fixture.session = try .init(cookie: "SID=old", accountIndex: 0, recoveryID: fixture.source?.id) }
            if mode == 3 { fixture.session = nil }
            do { _ = try await fixture.manager().fetch(isEnabled: { true }) }
            catch { XCTAssertEqual(error as? GeminiUsageError, mode == 3 ? .storedSessionMissing : .authExpired) }
            XCTAssertTrue(fixture.reads.isEmpty)
            XCTAssertTrue(fixture.saves.isEmpty)
        }
    }

    func testOnlyConfirmedExpiryTriggersRecovery() async throws {
        for error in [GeminiUsageError.network, .rateLimited, .requestRejected, .responseChanged, .noLimits, .keychain] {
            let fixture = try Fixture()
            fixture.fetchError = error
            do { _ = try await fixture.manager().fetch(isEnabled: { true }); XCTFail("Expected failure") }
            catch let caught { XCTAssertEqual(caught as? GeminiUsageError, error) }
            XCTAssertTrue(fixture.reads.isEmpty)
        }
        let fixture = try Fixture()
        fixture.session = try .init(cookie: "SID=valid", accountIndex: 2, recoveryID: fixture.source?.id,
                                   recoveryScope: fixture.source?.scopeFingerprint)
        _ = try await fixture.manager().fetch(isEnabled: { true })
        XCTAssertTrue(fixture.reads.isEmpty)
        XCTAssertTrue(fixture.saves.isEmpty)
    }

    func testRecoveryRevalidatesExactAccountBeforeNoninteractiveSave() async throws {
        let fixture = try Fixture()
        let source = try XCTUnwrap(fixture.source)
        let result = try await fixture.manager().fetch(isEnabled: { true })
        XCTAssertEqual(result?.usage.primaryUtilization, 24)
        XCTAssertEqual(fixture.requests.map(\.cookie), ["SID=old", "SID=fresh"])
        XCTAssertEqual(fixture.requests.map(\.accountIndex), [2, 2])
        XCTAssertEqual(fixture.reads.first?.databasePath, source.databasePath)
        XCTAssertEqual(fixture.reads.first?.id, source.id)
        XCTAssertEqual(fixture.session?.cookie, "SID=fresh")
        XCTAssertEqual(fixture.session?.recoveryID, source.id)
        XCTAssertEqual(fixture.session?.recoveryScope, source.scopeFingerprint)
        XCTAssertEqual(fixture.saves.count, 1)
        XCTAssertFalse(try XCTUnwrap(fixture.saves.first).1)
    }

    func testHTTP200GraphQLExpiryReachesConsentedRecovery() async throws {
        let fixture = try Fixture()
        fixture.fetchOverride = { session in
            if session.cookie == "SID=old" {
                _ = try GeminiUsageData.decode(GeminiAuthErrorFixture.data())
                XCTFail("The expired response must reach the recovery path")
            }
            return fixture.result(session)
        }
        let result = try await fixture.manager().fetch(isEnabled: { true })
        XCTAssertNotNil(result)
        XCTAssertEqual(fixture.requests.map(\.cookie), ["SID=old", "SID=fresh"])
        XCTAssertEqual(fixture.reads.map(\.id), [try XCTUnwrap(fixture.source).id])
        XCTAssertEqual(fixture.saves.count, 1)
        XCTAssertFalse(try XCTUnwrap(fixture.saves.first).1)
    }

    func testMixedGraphQLExpiryRecoversThenPollsWithoutManualConnection() async throws {
        let fixture = try Fixture()
        fixture.fetchOverride = { session in
            if session.cookie == "SID=old" {
                _ = try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData())
                XCTFail("The mixed authentication failure must reach recovery")
            }
            return fixture.result(session)
        }
        let manager = fixture.manager()
        let recovered = try await manager.fetch(isEnabled: { true })
        XCTAssertNotNil(recovered)
        fixture.now = fixture.now.addingTimeInterval(60)
        let next = try await manager.fetch(isEnabled: { true })
        XCTAssertNotNil(next)
        XCTAssertEqual(fixture.requests.map(\.cookie), ["SID=old", "SID=fresh", "SID=fresh"])
        XCTAssertEqual(fixture.reads.count, 1)
        XCTAssertEqual(fixture.attempt?.outcome, .succeeded)
        XCTAssertNil(fixture.source?.lastAttemptAt)
        XCTAssertEqual(fixture.saves.count, 1)
        XCTAssertFalse(try XCTUnwrap(fixture.saves.first).1)
    }

    func testEditingStoredScopeCannotRedirectAuthorizedRead() async throws {
        for field in ["databasePath", "profileID", "browserID", "storeKind"] {
            let fixture = try Fixture()
            let data = try JSONEncoder().encode(XCTUnwrap(fixture.source))
            var json = try XCTUnwrap(JSONSerialization.jsonObject(with: data) as? [String: Any])
            json[field] = ["databasePath": "/other/Profile/Cookies", "profileID": "/other/Profile",
                           "browserID": Browser.edge.rawValue, "storeKind": BrowserCookieStoreKind.primary.rawValue][field]
            fixture.source = try JSONDecoder().decode(GeminiRecoverySource.self, from: JSONSerialization.data(withJSONObject: json))
            let manager = fixture.manager()
            XCTAssertNil(manager.recoverySource)
            do { _ = try await manager.fetch(isEnabled: { true }); XCTFail("Changed scope must fail closed") }
            catch { XCTAssertEqual(error as? GeminiUsageError, .authExpired) }
            XCTAssertTrue(fixture.reads.isEmpty)
            XCTAssertNil(manager.recoverySource, "Unverified preferences must not restore checked consent in the form")
        }
        let source = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        var attempted = source
        attempted.lastAttemptAt = Date()
        XCTAssertEqual(attempted.scopeFingerprint, source.scopeFingerprint)
    }

    func testFailurePreservesCredentialsAndCooldownSurvivesManagerRestart() async throws {
        let fixture = try Fixture()
        fixture.readError = .accessDenied
        for elapsed in [0.0, 60.0, 901.0] {
            fixture.now = Date(timeIntervalSince1970: 1_800_000_000 + elapsed)
            do { _ = try await fixture.manager().fetch(isEnabled: { true }); XCTFail("Expected permission failure") }
            catch { XCTAssertEqual(error as? GeminiUsageError, .automaticReconnectNeedsAction) }
        }
        XCTAssertEqual(fixture.reads.count, 2)
        XCTAssertTrue(fixture.saves.isEmpty)
        XCTAssertEqual(fixture.session?.cookie, "SID=old")
        XCTAssertEqual(fixture.attempt?.outcome, .accessDenied)
    }

    func testOvernightFailuresKeepRetryingAndRecoverWithoutManualConnect() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fixture = try Fixture()
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager(), now: { fixture.now })
        let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
        vm.geminiState = .loaded(usage)
        vm.geminiLastUpdated = fixture.now
        let lastSuccess = fixture.now
        fixture.readError = .accessDenied
        for minute in 0..<12 * 60 {
            fixture.now = lastSuccess.addingTimeInterval(Double(minute) * 60)
            await vm.fetchGeminiIfShown()
        }
        XCTAssertEqual(fixture.reads.count, 48)
        XCTAssertEqual(vm.geminiLastUpdated, lastSuccess)
        XCTAssertEqual(vm.geminiRecoveryAttempt?.outcome, .accessDenied)
        fixture.readError = nil
        fixture.now = lastSuccess.addingTimeInterval(12 * 60 * 60)
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .loaded(usage))
        XCTAssertEqual(vm.geminiLastUpdated, fixture.now)
        XCTAssertEqual(fixture.reads.count, 49)
        XCTAssertEqual(vm.geminiRecoveryAttempt?.outcome, .succeeded)
        XCTAssertNil(fixture.source?.lastAttemptAt)
    }

    func testKeychainReadFailurePreservesUsageAndRetriesWithoutImportOrDisconnect() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fixture = try Fixture()
        fixture.loadError = .keychainRead
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager(), now: { fixture.now })
        let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
        vm.geminiState = .loaded(usage)
        vm.geminiLastUpdated = fixture.now
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .stale(usage, message: GeminiUsageError.keychainRead.message, loginRequired: false))
        XCTAssertEqual(vm.geminiLastUpdated, fixture.now)
        XCTAssertTrue(fixture.reads.isEmpty)
        XCTAssertTrue(fixture.requests.isEmpty)
        XCTAssertNotNil(fixture.session)
        XCTAssertNotNil(fixture.source)
        fixture.loadError = nil
        fixture.now.addTimeInterval(60)
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .loaded(usage))
        XCTAssertEqual(vm.geminiLastUpdated, fixture.now)
    }

    func testRecoveryDiagnosticsPersistOnlyTimeAndAllowlistedOutcome() throws {
        let name = UUID().uuidString
        let defaults = try XCTUnwrap(UserDefaults(suiteName: name))
        defer { defaults.removePersistentDomain(forName: name) }
        let diagnostics = GeminiRecoveryDiagnostics(defaults: defaults)
        let attempt = GeminiRecoveryAttempt(startedAt: Date(), outcome: .accessDenied)
        diagnostics.save(attempt)
        XCTAssertEqual(diagnostics.load(), attempt)
        let object = try XCTUnwrap(JSONSerialization.jsonObject(with: JSONEncoder().encode(attempt)) as? [String: Any])
        XCTAssertEqual(Set(object.keys), ["startedAt", "outcome"])
        diagnostics.save(nil)
        XCTAssertNil(diagnostics.load())
    }

    func testNonRecoveryErrorsAreRecordedWithoutReadingBrowser() async throws {
        for error in [GeminiUsageError.keychainRead, .requestRejected, .responseChanged, .network, .rateLimited] {
            let fixture = try Fixture()
            if error == .keychainRead { fixture.loadError = error }
            else { fixture.fetchError = error }
            let manager = fixture.manager()
            do { _ = try await manager.fetch(isEnabled: { true }); XCTFail() }
            catch { XCTAssertEqual(error as? GeminiUsageError, fixture.failure?.error) }
            XCTAssertEqual(fixture.failure?.error, error)
            XCTAssertEqual(fixture.failure?.recoveryConfigured, true)
            XCTAssertEqual(fixture.failure?.recoveryScopeVerified, error != .keychainRead)
            XCTAssertNil(fixture.attempt)
            XCTAssertTrue(fixture.reads.isEmpty)
            let saved = fixture.failure
            fixture.now.addTimeInterval(60)
            do { _ = try await manager.fetch(isEnabled: { true }) } catch { }
            XCTAssertEqual(fixture.failure, saved)
            XCTAssertEqual(fixture.failureWrites, 1)
        }
    }

    func testNewFailureEpisodeRecordsAgainAndManualConnectionKeepsEvidence() async throws {
        let fixture = try Fixture()
        fixture.loadError = .keychainRead
        let manager = fixture.manager()
        do { _ = try await manager.fetch(isEnabled: { true }) } catch { }
        let first = fixture.failure
        XCTAssertNil(manager.recoverySource)
        fixture.loadError = nil
        _ = try await manager.connect(cookie: "SID=manual", accountIndex: 2, recoverySource: fixture.source)
        XCTAssertEqual(fixture.failure, first, "Fixing the connection must not erase the failure that preceded it")
        XCTAssertEqual(manager.refreshFailure, first)
        fixture.now.addTimeInterval(60)
        fixture.fetchError = .requestRejected
        do { _ = try await manager.fetch(isEnabled: { true }) } catch { }
        XCTAssertEqual(fixture.failure?.error, .requestRejected)
        XCTAssertEqual(fixture.failure?.observedAt, fixture.now)
        fixture.fetchError = nil
        _ = try await manager.fetch(isEnabled: { true })
        let previous = fixture.failure
        XCTAssertEqual(previous?.error, .requestRejected)
        fixture.now.addTimeInterval(60)
        fixture.fetchError = .requestRejected
        do { _ = try await manager.fetch(isEnabled: { true }) } catch { }
        XCTAssertEqual(fixture.failure?.observedAt, fixture.now)
        XCTAssertNotEqual(fixture.failure, previous)
        XCTAssertTrue(manager.disconnect())
        XCTAssertNil(fixture.failure)
    }

    func testRefreshDiagnosticsHaveNoRawErrorOrIdentityFields() throws {
        let name = UUID().uuidString
        let defaults = try XCTUnwrap(UserDefaults(suiteName: name))
        defer { defaults.removePersistentDomain(forName: name) }
        let diagnostics = GeminiRefreshDiagnostics(defaults: defaults)
        let failure = GeminiRefreshFailure(observedAt: Date(), error: .requestRejected,
                                           recoveryConfigured: true, recoveryScopeVerified: true)
        diagnostics.save(failure)
        XCTAssertEqual(diagnostics.load(), failure)
        let object = try XCTUnwrap(JSONSerialization.jsonObject(with: JSONEncoder().encode(failure)) as? [String: Any])
        XCTAssertEqual(Set(object.keys), ["observedAt", "error", "recoveryConfigured", "recoveryScopeVerified"])
        XCTAssertEqual(object["error"] as? String, "requestRejected")
        diagnostics.save(nil)
        XCTAssertNil(diagnostics.load())
    }

    func testUnverifiedScopeIsRecordedButCannotAuthorizeRecovery() async throws {
        let fixture = try Fixture()
        fixture.session = try GeminiWebSession(cookie: "SID=old", accountIndex: 2)
        do { _ = try await fixture.manager().fetch(isEnabled: { true }) } catch { }
        XCTAssertEqual(fixture.failure?.error, .authExpired)
        XCTAssertEqual(fixture.failure?.recoveryConfigured, true)
        XCTAssertEqual(fixture.failure?.recoveryScopeVerified, false)
        XCTAssertTrue(fixture.reads.isEmpty)
    }

    func testMissingSessionRecordsLossWithoutUsingPreferencesAsCredentialAuthorization() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fixture = try Fixture()
        let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
        fixture.session = nil
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager())
        vm.geminiState = .loaded(usage)
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .stale(usage, message: GeminiUsageError.storedSessionMissing.message, loginRequired: true))
        XCTAssertEqual(fixture.failure?.error, .storedSessionMissing)
        XCTAssertEqual(fixture.failure?.recoveryScopeVerified, false)
        XCTAssertTrue(fixture.reads.isEmpty)
        let empty = try Fixture()
        empty.source = nil; empty.session = nil
        let result = try await empty.manager().fetch(isEnabled: { true })
        XCTAssertNil(result)
        XCTAssertNil(empty.failure, "A new account is not a failed existing connection")
    }

    func testManualReconnectRetainsLastAutomaticFailureForSameScope() async throws {
        let fixture = try Fixture()
        fixture.readError = .accessDenied
        let manager = fixture.manager()
        do { _ = try await manager.fetch(isEnabled: { true }); XCTFail() } catch { }
        let attempt = fixture.attempt
        _ = try await manager.connect(cookie: "SID=manual", accountIndex: 2, recoverySource: fixture.source)
        XCTAssertEqual(manager.recoveryAttempt, attempt)
        XCTAssertEqual(fixture.attempt, attempt)
        XCTAssertNil(fixture.source?.lastAttemptAt)
        _ = try await manager.connect(cookie: "SID=manual", accountIndex: 0, recoverySource: nil)
        XCTAssertNil(fixture.attempt)
    }

    func testSuccessfulRecoveryDoesNotBlockAnotherExpiryWithinFifteenMinutes() async throws {
        let fixture = try Fixture()
        for attempt in 0..<3 {
            let expired = try XCTUnwrap(fixture.session).cookie
            fixture.fetchOverride = { session in
                if session.cookie == expired { throw GeminiUsageError.authExpired }
                return fixture.result(session)
            }
            fixture.readOverride = { _ in "SID=fresh-\(attempt)" }
            var started = 0
            _ = try await fixture.manager().fetch(onRecoveryStarted: { started += 1 }, isEnabled: { true })
            XCTAssertEqual(started, 1)
            XCTAssertNil(fixture.source?.lastAttemptAt)
            fixture.now.addTimeInterval(60)
        }
        XCTAssertEqual(fixture.reads.count, 3)
        XCTAssertEqual(fixture.saves.count, 3)
    }

    func testHealthySavedSessionClearsLegacyOrFailedAttemptCooldown() async throws {
        let fixture = try Fixture()
        fixture.source?.lastAttemptAt = fixture.now
        fixture.fetchOverride = { fixture.result($0) }
        _ = try await fixture.manager().fetch(isEnabled: { true })
        XCTAssertNil(fixture.source?.lastAttemptAt)
        XCTAssertTrue(fixture.reads.isEmpty)
        fixture.fetchOverride = nil
        _ = try await fixture.manager().fetch(isEnabled: { true })
        XCTAssertEqual(fixture.reads.count, 1)
    }

    func testFailedSaveRetainsCooldownAndDoesNotAnnounceAnotherRecovery() async throws {
        let fixture = try Fixture()
        fixture.savingSucceeds = false
        var started = 0
        do {
            _ = try await fixture.manager().fetch(onRecoveryStarted: { started += 1 }, isEnabled: { true })
            XCTFail()
        } catch { XCTAssertEqual(error as? GeminiUsageError, .keychain) }
        XCTAssertEqual(fixture.source?.lastAttemptAt, fixture.now)
        fixture.now.addTimeInterval(60)
        do {
            _ = try await fixture.manager().fetch(onRecoveryStarted: { started += 1 }, isEnabled: { true })
            XCTFail()
        } catch { XCTAssertEqual(error as? GeminiUsageError, .automaticReconnectNeedsAction) }
        XCTAssertEqual(started, 1)
        XCTAssertEqual(fixture.reads.count, 1)
        XCTAssertEqual(fixture.session?.cookie, "SID=old")
    }

    func testViewModelRetainsUsageAndTimestampUntilRecoverySucceeds() async throws {
        let fixture = try Fixture()
        let started = expectation(description: "recovery started")
        let gate = Gate()
        fixture.readOverride = { _ in started.fulfill(); await gate.wait(); return "SID=fresh" }
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager())
        let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
        let updated = Date().addingTimeInterval(-300)
        vm.geminiState = .loaded(usage)
        vm.geminiLastUpdated = updated
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fetch = Task { await vm.fetchGeminiIfShown() }
        await fulfillment(of: [started], timeout: 2)
        XCTAssertEqual(vm.geminiState, .reconnecting(usage))
        XCTAssertEqual(vm.geminiUsage, usage)
        XCTAssertEqual(vm.geminiMenuBarValue, "24%")
        XCTAssertEqual(vm.geminiLastUpdated, updated)
        XCTAssertNil(vm.currentHistorySnapshot.geminiFiveHour)
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .reconnecting(usage), "An overlapping fetch must not end recovery feedback")
        XCTAssertEqual(fixture.reads.count, 1)
        gate.release()
        await fetch.value
        XCTAssertEqual(vm.geminiState, .loaded(usage))
        XCTAssertGreaterThan(try XCTUnwrap(vm.geminiLastUpdated), updated)
        XCTAssertEqual(vm.currentHistorySnapshot.geminiFiveHour, 24)
    }

    func testViewModelPreservesStaleUsageAfterFailureAndNeverFabricatesMissingData() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        for hasCache in [false, true] {
            let fixture = try Fixture()
            fixture.now = Date()
            fixture.readError = .accessDenied
            let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager())
            let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
            let updated = Date().addingTimeInterval(-300)
            if hasCache { vm.geminiState = .loaded(usage); vm.geminiLastUpdated = updated }
            await vm.fetchGeminiIfShown()
            if hasCache {
                XCTAssertEqual(vm.geminiState, .stale(usage, message: GeminiUsageError.automaticReconnectNeedsAction.message,
                                                     loginRequired: true))
                XCTAssertEqual(vm.geminiMenuBarValue, "24%")
                XCTAssertEqual(vm.geminiLastUpdated, updated)
            } else {
                XCTAssertEqual(vm.geminiState, .error(GeminiUsageError.automaticReconnectNeedsAction.message))
                XCTAssertNil(vm.geminiUsage)
                XCTAssertNil(vm.geminiLastUpdated)
            }
            XCTAssertNil(vm.currentHistorySnapshot.geminiFiveHour)
            await vm.fetchGeminiIfShown()
            XCTAssertEqual(fixture.reads.count, 1)
        }
    }

    func testTransientFailureKeepsNumbersWithoutRequestingLogin() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fixture = try Fixture()
        fixture.fetchError = .network
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager())
        let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
        vm.geminiState = .loaded(usage)
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .stale(usage, message: GeminiUsageError.network.message, loginRequired: false))
        XCTAssertTrue(fixture.reads.isEmpty)
        XCTAssertNil(vm.currentHistorySnapshot.geminiFiveHour)
        fixture.fetchOverride = { fixture.result($0) }
        await vm.fetchGeminiIfShown()
        XCTAssertEqual(vm.geminiState, .loaded(usage))
    }

    func testDisconnectDuringRecoveryClearsCachedUsageAndCannotBeUndone() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fixture = try Fixture()
        let started = expectation(description: "recovery started")
        let gate = Gate()
        fixture.readOverride = { _ in started.fulfill(); await gate.wait(); return "SID=late" }
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager())
        vm.geminiState = .loaded(fixture.result(try XCTUnwrap(fixture.session)).usage)
        vm.geminiLastUpdated = Date()
        let fetch = Task { await vm.fetchGeminiIfShown() }
        await fulfillment(of: [started], timeout: 2)
        XCTAssertTrue(vm.disconnectGemini())
        gate.release()
        await fetch.value
        XCTAssertEqual(vm.geminiState, .needsLogin)
        XCTAssertNil(vm.geminiUsage)
        XCTAssertNil(vm.geminiLastUpdated)
        XCTAssertNil(fixture.source)
        XCTAssertTrue(fixture.saves.isEmpty)
    }

    private func enableGeminiWithoutNotifications() -> () -> Void {
        let settings = AppSettings.shared
        let saved = (settings.showGemini, settings.usageAlertsEnabled, settings.resetAlertsEnabled,
                     settings.connectionAlertsEnabled)
        settings.showGemini = true
        settings.usageAlertsEnabled = false
        settings.resetAlertsEnabled = false
        settings.connectionAlertsEnabled = false
        return {
            settings.showGemini = saved.0
            settings.usageAlertsEnabled = saved.1
            settings.resetAlertsEnabled = saved.2
            settings.connectionAlertsEnabled = saved.3
        }
    }

    func testCancelledRecoveryDoesNotLeaveSpinnerOrMarkCachedDataFresh() async throws {
        let restore = enableGeminiWithoutNotifications()
        defer { restore() }
        let fixture = try Fixture()
        let started = expectation(description: "recovery started")
        let gate = Gate()
        fixture.readOverride = { _ in started.fulfill(); await gate.wait(); return "SID=late" }
        let vm = UsageViewModel(autoStart: false, geminiConnection: fixture.manager())
        let usage = fixture.result(try XCTUnwrap(fixture.session)).usage
        let updated = Date().addingTimeInterval(-300)
        vm.geminiState = .loaded(usage)
        vm.geminiLastUpdated = updated
        let fetch = Task { await vm.fetchGeminiIfShown() }
        await fulfillment(of: [started], timeout: 2)
        fetch.cancel()
        await fetch.value
        gate.release()
        XCTAssertEqual(vm.geminiState, .stale(usage, message: "gemini_refresh_interrupted".l, loginRequired: false))
        XCTAssertEqual(vm.geminiLastUpdated, updated)
        XCTAssertNil(vm.currentHistorySnapshot.geminiFiveHour)
        XCTAssertTrue(fixture.saves.isEmpty)
    }

    func testFailedRevalidationDoesNotSaveImportedCookie() async throws {
        for error in [GeminiUsageError.authExpired, .requestRejected, .noLimits, .network, .rateLimited] {
            let fixture = try Fixture()
            fixture.fetchOverride = { session in
                if session.cookie == "SID=old" { throw GeminiUsageError.authExpired }
                throw error
            }
            do { _ = try await fixture.manager().fetch(isEnabled: { true }); XCTFail("Expected validation failure") }
            catch { }
            XCTAssertTrue(fixture.saves.isEmpty)
            XCTAssertEqual(fixture.session?.cookie, "SID=old")
        }
    }

    func testManualConnectionOnlyPersistsOptInAfterSuccessfulValidation() async throws {
        let fixture = try Fixture()
        let manager = fixture.manager()
        let oldSource = fixture.source
        fixture.savingSucceeds = false
        do { _ = try await manager.connect(cookie: "SID=manual", accountIndex: 2, recoverySource: nil); XCTFail() }
        catch { XCTAssertEqual(error as? GeminiUsageError, .keychain) }
        XCTAssertEqual(fixture.source, oldSource)
        fixture.savingSucceeds = true
        _ = try await manager.connect(cookie: "SID=manual", accountIndex: 2, recoverySource: nil)
        XCTAssertNil(fixture.source)
        XCTAssertNil(fixture.session?.recoveryID)
        XCTAssertTrue(try XCTUnwrap(fixture.saves.last).1)
        let selected = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        _ = try await manager.connect(cookie: "SID=connected", accountIndex: 2, recoverySource: selected)
        XCTAssertEqual(fixture.source?.id, selected.id)
        XCTAssertEqual(fixture.session?.recoveryID, selected.id)
    }

    func testRevocationCancelsPendingReadAndLateCookieCannotRestoreConsent() async throws {
        let fixture = try Fixture()
        let started = expectation(description: "browser read started")
        let gate = Gate()
        fixture.readOverride = { _ in started.fulfill(); await gate.wait(); return "SID=late" }
        let manager = fixture.manager()
        let fetch = Task { try await manager.fetch(isEnabled: { true }) }
        await fulfillment(of: [started], timeout: 2)
        manager.disableRecovery()
        gate.release()
        do { _ = try await fetch.value; XCTFail("Revoked read must be discarded") }
        catch { XCTAssertTrue(error is CancellationError) }
        XCTAssertNil(fixture.source)
        XCTAssertTrue(fixture.saves.isEmpty)
        XCTAssertEqual(fixture.session?.cookie, "SID=old")
    }

    func testDisconnectOrNewConnectionWinsOverLateRevalidation() async throws {
        for reconnect in [false, true] {
            let fixture = try Fixture()
            let started = expectation(description: "candidate validation started")
            let gate = Gate()
            fixture.fetchOverride = { session in
                if session.cookie == "SID=old" { throw GeminiUsageError.authExpired }
                if session.cookie == "SID=fresh" { started.fulfill(); await gate.wait() }
                return fixture.result(session)
            }
            let manager = fixture.manager()
            let fetch = Task { try await manager.fetch(isEnabled: { true }) }
            await fulfillment(of: [started], timeout: 2)
            if reconnect { _ = try await manager.connect(cookie: "SID=new-connection", accountIndex: 0, recoverySource: nil) }
            else { XCTAssertTrue(manager.disconnect()) }
            gate.release()
            do { _ = try await fetch.value; XCTFail("Stale validation must not persist") }
            catch { XCTAssertTrue(error is CancellationError) }
            XCTAssertNil(fixture.source)
            XCTAssertEqual(fixture.session?.cookie, reconnect ? "SID=new-connection" : nil)
        }
    }

    func testHiddenProviderDoesNotReadAndHidingDuringImportDiscardsResult() async throws {
        let fixture = try Fixture()
        let manager = fixture.manager()
        let disabled = try await manager.fetch(isEnabled: { false })
        XCTAssertNil(disabled)
        XCTAssertTrue(fixture.requests.isEmpty)
        let started = expectation(description: "browser read started")
        let gate = Gate()
        var enabled = true
        fixture.readOverride = { _ in started.fulfill(); await gate.wait(); return "SID=late" }
        let fetch = Task { try await manager.fetch(isEnabled: { enabled }) }
        await fulfillment(of: [started], timeout: 2)
        enabled = false
        gate.release()
        do { _ = try await fetch.value; XCTFail() } catch { XCTAssertTrue(error is CancellationError) }
        XCTAssertEqual(fixture.requests.count, 1)
        XCTAssertTrue(fixture.saves.isEmpty)
    }

    func testReadTimeoutDoesNotBlockPollingOrStartOverlappingNativeReads() async throws {
        let fixture = try Fixture()
        let gate = Gate()
        fixture.readTimeout = 20_000_000
        fixture.readOverride = { _ in await gate.wait(); return "SID=late" }
        let manager = fixture.manager()
        for _ in 0..<2 {
            do { _ = try await manager.fetch(isEnabled: { true }); XCTFail("Read should time out") }
            catch { XCTAssertEqual(error as? GeminiUsageError, .automaticReconnectNeedsAction) }
            fixture.now = fixture.now.addingTimeInterval(901)
        }
        XCTAssertEqual(fixture.reads.count, 1)
        XCTAssertEqual(fixture.attempt?.outcome, .readerBusy)
        XCTAssertTrue(fixture.saves.isEmpty)
        gate.release()
        try await Task.sleep(nanoseconds: 30_000_000)
        XCTAssertTrue(fixture.saves.isEmpty)
        _ = try await manager.fetch(isEnabled: { true })
        XCTAssertEqual(fixture.reads.count, 2)
        XCTAssertEqual(fixture.session?.cookie, "SID=late")
    }

    func testRevocationPersistsEvenIfKeychainDeletionFails() async throws {
        let fixture = try Fixture()
        fixture.clearingSucceeds = false
        XCTAssertFalse(fixture.manager().disconnect())
        XCTAssertNil(fixture.source)
        XCTAssertNotNil(fixture.session)
        do { _ = try await fixture.manager().fetch(isEnabled: { true }); XCTFail() }
        catch { XCTAssertEqual(error as? GeminiUsageError, .authExpired) }
        XCTAssertTrue(fixture.reads.isEmpty)
    }
}
