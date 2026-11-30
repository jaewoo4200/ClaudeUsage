import XCTest
import SwiftUI
import SweetCookieKit
@testable import ClaudeUsage

final class BrowserConnectionTests: XCTestCase {
    private static let store = BrowserCookieStore(browser: .chrome,
        profile: .init(id: "/fixture/Profile 2", name: "Profile 2"), kind: .network,
        label: "Chrome Profile 2 (Network)", databaseURL: URL(fileURLWithPath: "/fixture/Cookies"))
    private static let claudeSession = "sk-ant-sid-" + String(repeating: "fixture", count: 8)

    private static func record(_ name: String, _ value: String = "fixture", domain: String = "google.com",
                               path: String = "/", scope: BrowserCookieScope = .domain, expires: Date? = nil) -> BrowserCookieRecord {
        .init(domain: domain, name: name, path: path, value: value, expires: expires,
              isSecure: true, isHTTPOnly: true, scope: scope)
    }

    func testConsentRequiredBeforeAnyStoreRead() async {
        let importer = BrowserSessionImporter(discover: { _ in [] }, read: { _, _ in
            XCTFail("No browser read is allowed before consent")
            return []
        })
        do {
            _ = try await importer.cookie(provider: .gemini, store: Self.store, consent: false)
            XCTFail("Missing consent accepted")
        } catch { XCTAssertEqual(error as? BrowserConnectionError, .consentRequired) }
    }

    func testOnlySelectedStoreAndExactProviderDomainsAreQueried() async throws {
        let importer = BrowserSessionImporter(discover: { _ in XCTFail("Must not scan for fallback accounts"); return [] }, read: { query, store in
            XCTAssertEqual(store, Self.store)
            XCTAssertEqual(query.domains, ["google.com", "gemini.google.com"])
            guard case .exact = query.domainMatch else { XCTFail("Broad domain query"); return [] }
            XCTAssertFalse(query.includeExpired)
            return [Self.record("SID"), Self.record("analytics", "discard")]
        })
        let cookie = try await importer.cookie(provider: .gemini, store: Self.store, consent: true)
        XCTAssertEqual(cookie, "SID=fixture")
    }

    func testSafariPlaceholderCannotTriggerImplicitStoreSearch() async {
        let store = BrowserCookieStore(browser: .safari, profile: .init(id: "safari.default", name: "Default"),
                                       kind: .safari, label: "Safari", databaseURL: nil)
        let importer = BrowserSessionImporter(discover: { _ in [] }, read: { _, _ in
            XCTFail("A store without a concrete database must not be read"); return []
        })
        do {
            _ = try await importer.cookie(provider: .gemini, store: store, consent: true)
            XCTFail("Implicit store search was allowed")
        } catch { XCTAssertEqual(error as? BrowserConnectionError, .accessDenied) }
    }

    func testBackgroundImportForbidsPermissionUIInsideDetachedRead() async throws {
        let importer = BrowserSessionImporter(discover: { _ in XCTFail("No discovery during recovery"); return [] },
            read: { _, store in
                XCTAssertTrue(BrowserCookieKeychainAccessGate.isUserInteractionDisallowed)
                XCTAssertEqual(store.databaseURL, Self.store.databaseURL)
                return [Self.record("SID")]
            })
        let cookie = try await importer.cookie(provider: .gemini, store: Self.store, consent: true, allowInteraction: false)
        XCTAssertEqual(cookie, "SID=fixture")
        XCTAssertFalse(BrowserCookieKeychainAccessGate.isUserInteractionDisallowed)
    }

    @MainActor
    func testAutomaticRecoveryRequiresSeparateConsentAndNeverAppliesToManualOrClaude() async throws {
        for (provider, manual, optIn) in [(BrowserSessionProvider.gemini, false, false),
                                         (.gemini, false, true), (.gemini, true, true), (.claude, false, true)] {
            let model = BrowserConnectionModel(importer: .init(discover: { _ in [] }, read: { _, _ in
                provider == .gemini ? [Self.record("SID")] : [Self.record("sessionKey", Self.claudeSession, domain: "claude.ai")]
            }))
            XCTAssertFalse(model.automaticRecoveryConsent)
            model.selectedStore = Self.store
            model.consent = true
            model.manual = manual
            model.secret = "SID=fixture"
            model.automaticRecoveryConsent = optIn
            model.accountIndex = 2
            let accepted = expectation(description: "source validation")
            model.connect(provider: provider) { _, account, source in
                XCTAssertEqual(account, 2)
                if provider == .gemini && !manual && optIn {
                    XCTAssertEqual(source?.profileID, Self.store.profile.id)
                    XCTAssertEqual(source?.databasePath, Self.store.databaseURL?.path)
                    XCTAssertEqual(source?.accountIndex, 2)
                } else { XCTAssertNil(source) }
                accepted.fulfill()
            }
            await fulfillment(of: [accepted], timeout: 3)
            model.cancel()
            XCTAssertFalse(model.automaticRecoveryConsent)
        }
    }

    func testDomainHostOnlyPathExpiryAndCookieNameBoundaries() throws {
        let records = [
            Self.record("SID", "valid"),
            Self.record("HSID", "hostOnlyRoot", scope: .hostOnly),
            Self.record("SSID", "wrongHost", domain: "accounts.google.com"),
            Self.record("APISID", "suffixAttack", domain: "notgoogle.com"),
            Self.record("SAPISID", "expired", expires: Date(timeIntervalSince1970: 1)),
            Self.record("SIDCC", "wrongPath", path: "/usage"),
            Self.record("__Secure-1PSID", "invalidPath", path: "/_/Bard"),
            Self.record("__Secure-3PSID", "hostOnlyGemini", domain: "gemini.google.com", scope: .hostOnly),
            Self.record("__Secure-1PSIDTS", "inject; X=bad"),
            Self.record("__Secure-3PSIDTS", "inject\r\nX: bad"),
            Self.record("tracking", "unrelated")
        ]
        XCTAssertEqual(try BrowserSessionImporter.header(records: records, provider: .gemini),
                       "SID=valid; __Secure-3PSID=hostOnlyGemini")
        XCTAssertThrowsError(try BrowserSessionImporter.header(records: [Self.record("SID", scope: .hostOnly)], provider: .gemini))
    }

    func testClaudeSessionAndOrganizationRemainScoped() throws {
        let records = [Self.record("sessionKey", Self.claudeSession, domain: "claude.ai"),
                       Self.record("lastActiveOrg", "organization-fixture", domain: "claude.ai"),
                       Self.record("sessionKey", "foreign", domain: "evil.claude.ai"),
                       Self.record("SID", "googleCredential"),
                       Self.record("tracking", "discard", domain: "claude.ai")]
        XCTAssertEqual(try BrowserSessionImporter.header(records: records, provider: .claude),
                       "lastActiveOrg=organization-fixture; sessionKey=" + Self.claudeSession)
        XCTAssertThrowsError(try BrowserSessionImporter.header(records: [Self.record("sessionKey", "invalid", domain: "claude.ai")], provider: .claude))
    }

    func testConflictingSessionsAreRejectedInsteadOfSelectingAnAccount() throws {
        XCTAssertThrowsError(try BrowserSessionImporter.header(records: [Self.record("SID", "one"), Self.record("SID", "two")], provider: .gemini)) {
            XCTAssertEqual($0 as? BrowserConnectionError, .ambiguous)
        }
        XCTAssertEqual(try BrowserSessionImporter.header(records: [Self.record("SID"), Self.record("SID")], provider: .gemini), "SID=fixture")
    }

    func testPermissionFailureIsSanitizedWithoutAnotherProfileAttempt() async {
        let importer = BrowserSessionImporter(discover: { _ in XCTFail("Must not fall back"); return [] }, read: { _, store in
            XCTAssertEqual(store, Self.store)
            throw BrowserCookieError.accessDenied(browser: .chrome, details: "sensitive-private-detail")
        })
        do {
            _ = try await importer.cookie(provider: .claude, store: Self.store, consent: true)
            XCTFail("Denied read succeeded")
        } catch { XCTAssertEqual(error as? BrowserConnectionError, .accessDenied) }
    }

    @MainActor
    func testProfileDiscoveryDoesNotReadCredentialsOrGrantConsent() async {
        let model = BrowserConnectionModel(importer: .init(discover: { browser in
            XCTAssertEqual(browser, .chrome); return [Self.store]
        }, read: { _, _ in XCTFail("Discovery must not read sessions"); return [] }))
        await model.reloadProfiles()
        XCTAssertEqual(model.selectedStore, Self.store)
        XCTAssertFalse(model.consent)
        XCTAssertFalse(model.canConnect)
    }

    @MainActor
    func testReopenedConnectionRetainsExistingRecoveryConsentOnlyForExactScope() async throws {
        let source = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        let other = BrowserCookieStore(browser: .chrome, profile: .init(id: "/other", name: "Other"),
            kind: .primary, label: "Other", databaseURL: URL(fileURLWithPath: "/other/Cookies"))
        for found in [[other, Self.store], [other]] {
            let model = BrowserConnectionModel(importer: .init(discover: { _ in found }, read: { _, _ in
                XCTFail("Reopening the form must not read credentials"); return []
            }), preferredSource: source)
            await model.reloadProfiles()
            XCTAssertEqual(model.accountIndex, 2)
            XCTAssertEqual(model.selectedStore?.profile.id, found.count == 2 ? Self.store.profile.id : nil)
            XCTAssertFalse(model.consent)
            XCTAssertEqual(model.automaticRecoveryConsent, found.count == 2)
        }
    }

    @MainActor
    func testReconnectKeepsApprovedSourceButNewAccountAndManualModeNeedFreshConsent() async throws {
        let source = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        let model = BrowserConnectionModel(importer: .init(discover: { _ in [Self.store] }, read: { _, _ in
            [Self.record("SID")]
        }), preferredSource: source)
        await model.reloadProfiles()
        model.selectionChanged()
        XCTAssertTrue(model.automaticRecoveryConsent)
        XCTAssertFalse(model.consent)
        model.consent = true
        let accepted = expectation(description: "existing authorization retained")
        model.connect(provider: .gemini) { _, _, value in
            XCTAssertEqual(value?.id, source.id)
            XCTAssertEqual(value?.approvedAt, source.approvedAt)
            accepted.fulfill()
        }
        await fulfillment(of: [accepted], timeout: 3)
        model.accountIndex = 1; model.selectionChanged()
        XCTAssertFalse(model.automaticRecoveryConsent)
        XCTAssertFalse(model.consent)
        model.accountIndex = 2; model.manual = true; model.selectionChanged()
        XCTAssertFalse(model.automaticRecoveryConsent)
        model.manual = false; model.selectionChanged()
        XCTAssertTrue(model.automaticRecoveryConsent)
        model.cancel(); model.selectionChanged()
        XCTAssertFalse(model.automaticRecoveryConsent)
    }

    @MainActor
    func testExplicitlyUncheckingRecoveryIsRespectedOnReconnect() async throws {
        let source = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        let model = BrowserConnectionModel(importer: .init(discover: { _ in [Self.store] }, read: { _, _ in
            [Self.record("SID")]
        }), preferredSource: source)
        await model.reloadProfiles()
        model.automaticRecoveryConsent = false
        model.consent = true
        let accepted = expectation(description: "recovery disabled")
        model.connect(provider: .gemini) { _, _, value in
            XCTAssertNil(value)
            accepted.fulfill()
        }
        await fulfillment(of: [accepted], timeout: 3)
        await Task.yield()
        model.selectionChanged()
        XCTAssertFalse(model.automaticRecoveryConsent)
    }

    @MainActor
    func testConnectedGeminiRecoveryControlsRenderInBothLanguagesAndAppearances() throws {
        let language = LanguageStore.shared
        let original = language.current
        defer { language.current = original }
        let source = try GeminiRecoverySource(store: Self.store, accountIndex: 2, consent: true)
        for lang in AppLanguage.allCases {
            language.current = lang
            for appearance in [NSAppearance.Name.aqua, .darkAqua] {
                let model = BrowserConnectionModel(importer: .init(discover: { _ in [Self.store] }, read: { _, _ in
                    XCTFail("Render must not access a browser"); return []
                }), preferredSource: source)
                model.message = "gemini_reconnect_needs_action".l
                let host = NSHostingView(rootView: BrowserConnectionForm(provider: .gemini, model: model,
                    onConnect: { _, _, _ in }, recoverySource: source,
                    recoveryAttempt: .init(startedAt: Date(timeIntervalSince1970: 1_800_000_000), outcome: .readerBusy),
                    refreshFailure: .init(observedAt: Date(timeIntervalSince1970: 1_800_000_000), error: .keychainRead,
                                          recoveryConfigured: true, recoveryScopeVerified: false),
                    onDisableRecovery: {}))
                let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 470, height: 560),
                    styleMask: [.titled], backing: .buffered, defer: false)
                window.isReleasedWhenClosed = false
                window.appearance = NSAppearance(named: appearance)
                window.contentView = host
                defer { window.contentView = nil; window.close() }
                host.layoutSubtreeIfNeeded()
                XCTAssertEqual(host.fittingSize, NSSize(width: 470, height: 560))
                let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
                window.appearance?.performAsCurrentDrawingAppearance { host.cacheDisplay(in: host.bounds, to: bitmap) }
                let png = try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
                try png.write(to: URL(fileURLWithPath: "/private/tmp/ClaudeUsage-gemini-recovery-\(lang.rawValue)-\(appearance.rawValue).png"))
            }
        }
    }

    @MainActor
    func testCancelledImportCannotReachValidationOrPersistence() async {
        let started = expectation(description: "import started")
        let finished = expectation(description: "import returned")
        let gate = DispatchSemaphore(value: 0)
        let model = BrowserConnectionModel(importer: .init(discover: { _ in [] }, read: { _, _ in
            started.fulfill()
            _ = gate.wait(timeout: .now() + 3)
            finished.fulfill()
            return [Self.record("SID")]
        }))
        model.selectedStore = Self.store
        model.consent = true
        model.connect(provider: .gemini) { _, _, _ in XCTFail("Cancelled credentials must not be validated or saved") }
        await fulfillment(of: [started], timeout: 3)
        model.cancel()
        gate.signal()
        await fulfillment(of: [finished], timeout: 3)
        await Task.yield()
        XCTAssertFalse(model.busy)
        XCTAssertFalse(model.consent)
        XCTAssertTrue(model.secret.isEmpty)
        XCTAssertNil(model.message)
    }

    @MainActor
    func testManualFallbackNeverReadsBrowserAndPreservesAccountIndex() async {
        let accepted = expectation(description: "validated session")
        let model = BrowserConnectionModel(importer: .init(discover: { _ in [] }, read: { _, _ in
            XCTFail("Manual input must not read browser"); return []
        }))
        model.manual = true; model.secret = "SID=fixture"; model.accountIndex = 2; model.consent = true
        model.connect(provider: .gemini) { cookie, account, source in
            XCTAssertNil(source)
            XCTAssertEqual(cookie, "SID=fixture"); XCTAssertEqual(account, 2); accepted.fulfill()
        }
        await fulfillment(of: [accepted], timeout: 3)
        await Task.yield()
        XCTAssertTrue(model.secret.isEmpty)
        XCTAssertFalse(model.busy)
    }

    @MainActor
    func testBothConnectionFormsFitLanguagesAppearancesAndAdvancedMode() throws {
        let language = LanguageStore.shared
        let original = language.current
        defer { language.current = original }
        let output = URL(fileURLWithPath: "/private/tmp/ClaudeUsage-browser-previews", isDirectory: true)
        try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
        for lang in AppLanguage.allCases {
            language.current = lang
            for provider in [BrowserSessionProvider.claude, .gemini] {
                for manual in [false, true] {
                    for appearance in [NSAppearance.Name.aqua, .darkAqua] {
                        let model = BrowserConnectionModel(importer: .init(discover: { _ in [Self.store] }, read: { _, _ in XCTFail("Rendering must not read sessions"); return [] }))
                        model.stores = [Self.store]; model.selectedStore = Self.store; model.manual = manual
                        model.message = BrowserConnectionError.accessDenied.message
                        let host = NSHostingView(rootView: BrowserConnectionForm(provider: provider, model: model, onConnect: { _, _, _ in }))
                        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 470, height: 560), styleMask: [.titled], backing: .buffered, defer: false)
                        window.isReleasedWhenClosed = false
                        window.appearance = NSAppearance(named: appearance)
                        window.contentView = host
                        defer { window.contentView = nil; window.close() }
                        host.layoutSubtreeIfNeeded()
                        XCTAssertEqual(host.fittingSize.width, 470, accuracy: 1)
                        XCTAssertEqual(host.fittingSize.height, 560, accuracy: 1)
                        let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
                        window.appearance?.performAsCurrentDrawingAppearance { host.cacheDisplay(in: host.bounds, to: bitmap) }
                        let png = try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
                        try png.write(to: output.appendingPathComponent("\(provider)-\(lang.rawValue)-\(manual)-\(appearance.rawValue).png"))
                    }
                }
            }
        }
    }
}
