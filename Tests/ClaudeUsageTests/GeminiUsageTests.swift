import AppKit
import SwiftUI
import XCTest
@testable import ClaudeUsage

final class GeminiUsageTests: XCTestCase {
    private func payload(_ pools: String, tier: String = "TIER1") -> Data {
        Data("""
        )]}'
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":{"subscriptionTier":"\(tier)","pools":[\(pools)]}}}}}]
        """.utf8)
    }

    private func pool(_ type: String, _ fraction: String, reset: String = "2026-11-25T00:22:00.000Z") -> String {
        """
        {"poolType":"\(type)","percentageUsed":\(fraction),"gxu":{"windowRefreshesAt":"\(reset)"}}
        """
    }

    func testFractionsAreUsedPercentagesAndResetsStayIndependent() throws {
        let usage = try GeminiUsageData.decode(payload(
            pool("GXU_FIVE_HOURLY", "0.01", reset: "2026-11-24T03:22:00Z") + "," + pool("GXU_WEEKLY", "0.02")))
        XCTAssertEqual(usage.fiveHour?.utilization, 1)
        XCTAssertEqual(usage.weekly?.utilization, 2)
        XCTAssertEqual(usage.planDisplayName, "Pro")
        XCTAssertNotNil(usage.fiveHour?.resetsAt)
        XCTAssertNotNil(usage.weekly?.resetsAt)
        XCTAssertNotEqual(usage.fiveHour?.resetsAt, usage.weekly?.resetsAt)
        let changed = try GeminiUsageData.decode(payload(pool("GXU_WEEKLY", "0.24")))
        XCTAssertEqual(changed.primaryUtilization, 24)
    }

    func testZeroMissingAndUnknownWindowsAreNotConflated() throws {
        let zero = try GeminiUsageData.decode(payload(pool("GXU_WEEKLY", "0", reset: "invalid")))
        XCTAssertNil(zero.fiveHour)
        XCTAssertEqual(zero.weekly?.utilization, 0)
        XCTAssertNil(zero.weekly?.resetsAt)
        for pools in ["", pool("GXU_WEEKLY", "null"), pool("GXU_WEEKLY", "-0.2"), pool("CLI_DAILY", "0.4")] {
            XCTAssertThrowsError(try GeminiUsageData.decode(payload(pools))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .noLimits)
            }
        }
        let capped = try GeminiUsageData.decode(payload(pool("GXU_WEEKLY", "1.2"), tier: "NEW_TIER"))
        XCTAssertEqual(capped.weekly?.utilization, 100)
        XCTAssertEqual(capped.planDisplayName, "Gemini app")
    }

    func testChangedResponseAndExpiredSessionAreExplicit() {
        for raw in ["{}", "[]", "not-json", "[{\"data\":{\"viewer\":{}}}]", "[{\"errors\":[{}]}]"] {
            XCTAssertThrowsError(try GeminiUsageData.decode(Data(raw.utf8))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        for raw in ["[{\"data\":{\"viewer\":null}}]"] {
            XCTAssertThrowsError(try GeminiUsageData.decode(Data(raw.utf8))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .authExpired)
            }
        }
        for raw in ["<html>Sign in</html>", "<html>Temporary challenge</html>"] {
            XCTAssertThrowsError(try GeminiUsageData.decode(Data(raw.utf8))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .requestRejected)
            }
        }
    }

    func testGraphQLAuthenticationErrorIsNotASchemaChange() throws {
        for path in [nil, [], ["viewer"], ["viewer", "rpcs"], ["viewer", "rpcs", "getUsageInfo"]] as [[String]?] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.data(path: path))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .authExpired)
            }
        }
        let rootFailure = Data("""
        [{"data":null,"errors":[{"extensions":{"status":{"code":16}}}]}]
        """.utf8)
        XCTAssertThrowsError(try GeminiUsageData.decode(rootFailure)) { error in
            XCTAssertEqual(error as? GeminiUsageError, .authExpired)
        }
        let mixed = Data("""
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},"errors":[
          {"path":["viewer","recommendations",0],"extensions":{"status":{"code":7}}},
          "unknown auxiliary error",
          {"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":16}}}
        ]}]
        """.utf8)
        XCTAssertThrowsError(try GeminiUsageData.decode(mixed)) { error in
            XCTAssertEqual(error as? GeminiUsageError, .authExpired)
        }
    }

    func testDeniedUsageWithSiblingAuthenticationFailureTriggersRecovery() throws {
        for path in [["viewer", "rpcs", "auxiliary"], ["viewer", "auxiliary", "rpcs", "lookup"]] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData(authPath: path))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .authExpired)
            }
        }
        let valid: [String: Any] = ["pools": [["poolType": "GXU_WEEKLY", "percentageUsed": 0.31]]]
        XCTAssertEqual(try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData(usage: valid)).weekly?.utilization, 31)
    }

    func testMixedErrorsRequireBothScopedPermissionAndAuthenticationSignals() throws {
        for path: Any in [["unrelated", "rpcs", "lookup"], ["viewer", "recommendations"],
                         ["viewer", "", "rpcs", "lookup"], ["viewer", "recommendations", 0], 42] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData(authPath: path))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        for code: Any in [8, 13, 14, "16", NSNull()] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData(authCode: code))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        for code in [8, 13, 14] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData(usageCode: code))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        for path: Any in [NSNull(), [], ["viewer", "rpcs", "other"], 42] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.mixedData(usagePath: path))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        let separateEnvelopes = Data("""
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},
          "errors":[{"path":["viewer","rpcs","getUsageInfo"],"extensions":{"status":{"code":7}}}]},
         {"errors":[{"path":["viewer","auxiliary","rpcs","lookup"],"extensions":{"status":{"code":16}}}]}]
        """.utf8)
        XCTAssertThrowsError(try GeminiUsageData.decode(separateEnvelopes)) { error in
            XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
        }
    }

    func testGraphQLErrorsDoNotInvalidateAvailableUsageOrInventExpiry() throws {
        let valid: [String: Any] = ["subscriptionTier": "TIER1", "pools": [
            ["poolType": "GXU_WEEKLY", "percentageUsed": 0.31]
        ]]
        let usage = try GeminiUsageData.decode(GeminiAuthErrorFixture.data(usage: valid))
        XCTAssertEqual(usage.weekly?.utilization, 31)
        for code: Any in [7, 8, 13, 14, 401, "16", NSNull()] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.data(code: code))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        for path in [["viewer", "rpcs", "getUpgradeInfo"], ["unrelated", "getUsageInfo"]] {
            XCTAssertThrowsError(try GeminiUsageData.decode(GeminiAuthErrorFixture.data(path: path))) { error in
                XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
            }
        }
        let messageOnly = Data("""
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},"errors":[{"message":"UNAUTHENTICATED"}]}]
        """.utf8)
        XCTAssertThrowsError(try GeminiUsageData.decode(messageOnly)) { error in
            XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
        }
        let invalidPath = Data("""
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":null}}},
          "errors":[{"path":42,"extensions":{"status":{"code":16}}}]}]
        """.utf8)
        XCTAssertThrowsError(try GeminiUsageData.decode(invalidPath)) { error in
            XCTAssertEqual(error as? GeminiUsageError, .responseChanged)
        }
        let malformedErrors = Data("""
        [{"data":{"viewer":{"rpcs":{"getUsageInfo":{"pools":[{"poolType":"GXU_WEEKLY","percentageUsed":0}]}}}},
          "errors":"unexpected auxiliary field"}]
        """.utf8)
        XCTAssertEqual(try GeminiUsageData.decode(malformedErrors).weekly?.utilization, 0)
    }

    func testHTTP200AuthenticationErrorCannotRenewSession() async throws {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.protocolClasses = [GeminiFixtureProtocol.self]
        let transport = URLSession(configuration: configuration)
        defer { transport.invalidateAndCancel(); GeminiFixtureProtocol.headers = [:] }
        GeminiFixtureProtocol.status = 200
        GeminiFixtureProtocol.body = try GeminiAuthErrorFixture.data()
        GeminiFixtureProtocol.headers = ["Set-Cookie": "SID=invalid; Domain=.google.com; Path=/; Secure"]
        let session = try GeminiWebSession(cookie: "SID=fixture", accountIndex: 0)
        do {
            _ = try await GeminiUsageService.fetchSnapshot(session: session, transport: transport)
            XCTFail("An HTTP 200 authentication failure must not return usage or rotated credentials")
        } catch { XCTAssertEqual(error as? GeminiUsageError, .authExpired) }
    }

    func testSessionRenewalIsRestrictedAndPreservesAccount() throws {
        let session = try GeminiWebSession(cookie: "SID=fixture; __Secure-1PSID=original", accountIndex: 2)
        let url = try XCTUnwrap(GeminiUsageService.request(session: session).url)
        func response(_ cookie: String, status: Int = 200, source: URL? = nil) throws -> HTTPURLResponse {
            try XCTUnwrap(HTTPURLResponse(url: source ?? url, statusCode: status, httpVersion: nil,
                                         headerFields: ["Set-Cookie": cookie]))
        }
        let update = "__Secure-1PSID=rotated; Domain=.google.com; Path=/; Secure; HttpOnly"
        let refreshed = try session.refreshed(from: response(update))
        XCTAssertEqual(refreshed.cookie, "SID=fixture; __Secure-1PSID=rotated")
        XCTAssertEqual(refreshed.accountIndex, 2)
        XCTAssertEqual(try refreshed.refreshed(from: response(update)), refreshed)
        for invalid in [
            "analytics=discard; Domain=.google.com; Path=/; Secure",
            "SID=invalid; Domain=.example.com; Path=/; Secure",
            "SID=invalid; Domain=.google.com; Path=/other; Secure",
            "SID=invalid; Domain=.google.com; Path=/",
            "SID=invalid; Domain=.gemini.google.com.evil.example; Path=/; Secure"
        ] { XCTAssertEqual(try session.refreshed(from: response(invalid)), session) }
        XCTAssertEqual(try session.refreshed(from: response(update, status: 302)), session)
        XCTAssertEqual(try session.refreshed(from: response(update, source: URL(string: "https://accounts.google.com/"))), session)
        XCTAssertEqual(try session.refreshed(from: response(update, source: URL(string: "http://gemini.google.com/"))), session)
        let deleted = try session.refreshed(from: response("__Secure-1PSID=gone; Domain=.google.com; Path=/; Secure; Max-Age=0"))
        XCTAssertEqual(deleted.cookie, "SID=fixture")
    }

    func testRenewalOnlyAccompaniesValidUsage() async throws {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.protocolClasses = [GeminiFixtureProtocol.self]
        let transport = URLSession(configuration: configuration)
        defer { transport.invalidateAndCancel(); GeminiFixtureProtocol.headers = [:] }
        let session = try GeminiWebSession(cookie: "SID=fixture", accountIndex: 0)
        GeminiFixtureProtocol.status = 200
        GeminiFixtureProtocol.headers = ["Set-Cookie": "SID=renewed; Domain=.google.com; Path=/; Secure"]
        GeminiFixtureProtocol.body = payload(pool("GXU_WEEKLY", "0.31"))
        let result = try await GeminiUsageService.fetchSnapshot(session: session, transport: transport)
        XCTAssertEqual(result.usage.primaryUtilization, 31)
        XCTAssertEqual(result.session.cookie, "SID=renewed")
        GeminiFixtureProtocol.body = Data("<html>Challenge</html>".utf8)
        do {
            _ = try await GeminiUsageService.fetchSnapshot(session: session, transport: transport)
            XCTFail("Must not return renewed credentials from an invalid usage response")
        } catch { XCTAssertEqual(error as? GeminiUsageError, .requestRejected) }
    }

    func testSessionValidationAndRequestAreScopedToGemini() throws {
        let session = try GeminiWebSession(cookie: "Cookie: SID=fixture; analytics=discard; __Secure-1PSID=fixture2", accountIndex: 1)
        XCTAssertEqual(session.cookie, "SID=fixture; __Secure-1PSID=fixture2")
        for cookie in ["", "random=value", "SID=fixture\r\nX-Injected: yes", "SID=fixture\0"] {
            XCTAssertThrowsError(try GeminiWebSession(cookie: cookie, accountIndex: 0))
        }
        XCTAssertThrowsError(try GeminiWebSession(cookie: "SID=fixture", accountIndex: -1))
        let request = try GeminiUsageService.request(session: session)
        XCTAssertEqual(request.url?.host, "gemini.google.com")
        XCTAssertEqual(request.url?.scheme, "https")
        XCTAssertEqual(request.httpMethod, "GET")
        XCTAssertEqual(request.value(forHTTPHeaderField: "X-Goog-AuthUser"), "1")
        let items = try XCTUnwrap(URLComponents(url: try XCTUnwrap(request.url), resolvingAgainstBaseURL: false)?.queryItems)
        XCTAssertEqual(items.first { $0.name == "authuser" }?.value, "1")
        XCTAssertEqual(items.first { $0.name == "query_signature" }?.value,
                       "2/dWbCvkVB0X16r9NPnxifeOAAqdCqMf0xeWvau9yPy7g=")
        let variables = try XCTUnwrap(items.first { $0.name == "variables" }?.value?.data(using: .utf8))
        XCTAssertNoThrow(try JSONSerialization.jsonObject(with: variables))
        XCTAssertFalse(request.url!.absoluteString.contains("fixture"))
        let defaultRequest = try GeminiUsageService.request(session: .init(cookie: "SID=fixture", accountIndex: 0))
        XCTAssertNil(defaultRequest.value(forHTTPHeaderField: "X-Goog-AuthUser"))
        XCTAssertFalse(try XCTUnwrap(defaultRequest.url).absoluteString.contains("authuser"))
    }

    func testHTTPFailuresDoNotBecomeZeroOrLeakBodies() async throws {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.protocolClasses = [GeminiFixtureProtocol.self]
        let transport = URLSession(configuration: configuration)
        defer { transport.invalidateAndCancel() }
        let session = try GeminiWebSession(cookie: "SID=fixture", accountIndex: 0)
        for (status, expected) in [(302, GeminiUsageError.requestRejected), (401, .authExpired), (403, .requestRejected),
                                   (429, .rateLimited), (500, .network)] {
            GeminiFixtureProtocol.status = status
            do {
                _ = try await GeminiUsageService.fetch(session: session, transport: transport)
                XCTFail("HTTP \(status) must not produce usage")
            } catch { XCTAssertEqual(error as? GeminiUsageError, expected) }
        }
        GeminiFixtureProtocol.status = 200
        GeminiFixtureProtocol.body = payload(pool("GXU_WEEKLY", "0.31"))
        let usage = try await GeminiUsageService.fetch(session: session, transport: transport)
        XCTAssertEqual(usage.primaryUtilization, 31)
    }

    @MainActor
    func testVisibilityHistoryMimoAndMenuUseOnlyLoadedGemini() throws {
        let settings = AppSettings.shared
        let original = (settings.showClaude, settings.showCodex, settings.showGemini)
        defer {
            settings.showClaude = true; settings.showCodex = original.1
            settings.showGemini = original.2; settings.showClaude = original.0
        }
        settings.showGemini = true
        settings.showClaude = false
        settings.showCodex = false
        XCTAssertEqual(settings.visibleProviders, [.gemini])
        settings.showGemini = false
        XCTAssertTrue(settings.showGemini, "Cannot hide the final service")
        let vm = UsageViewModel(autoStart: false)
        vm.geminiState = .loaded(try GeminiUsageData.decode(payload(pool("GXU_WEEKLY", "0.84"))))
        XCTAssertEqual(vm.geminiMenuBarValue, "84%")
        XCTAssertEqual(vm.geminiDisplayMetrics.map(\.isWeekly), [true])
        XCTAssertEqual(vm.currentHistorySnapshot.pressureSource?.provider, .gemini)
        XCTAssertEqual(PetMood.resolve(snapshot: vm.currentHistorySnapshot, trend: .empty), .sleepy)
        XCTAssertNil(vm.todayTokenSummary(localCollectionEnabled: true).total)
        let sample = UsageHistorySample(timestamp: Date(), snapshot: vm.currentHistorySnapshot)
        let decoded = try JSONDecoder().decode(UsageHistorySample.self, from: JSONEncoder().encode(sample))
        XCTAssertEqual(decoded.geminiWeekly, 84)
        XCTAssertNil(decoded.snapshot.visible(showClaude: false, showCodex: false, showGemini: false).pressure)
        XCTAssertEqual(UsageHistoryDashboardView.pressure(in: sample, scope: .gemini), 84)
        vm.geminiState = .error("fixture")
        XCTAssertEqual(vm.geminiMenuBarValue, "!")
        XCTAssertTrue(vm.geminiDisplayMetrics.isEmpty)
        XCTAssertNil(vm.currentHistorySnapshot.pressure)
    }

    func testOldHistoryStillDecodesAndGeminiNotificationsStaySeparate() throws {
        let old = try JSONDecoder().decode(UsageHistorySample.self, from: Data("{\"timestamp\":0,\"claudeWeekly\":14}".utf8))
        XCTAssertNil(old.geminiWeekly)
        XCTAssertEqual(old.snapshot.pressure, 14)
        var policy = UsageAlertPolicy()
        let metric = UsageDisplayMetric(id: "seven_day", title: "7-day", utilization: 91, resetsAt: nil, isWeekly: true)
        _ = policy.success(provider: .gemini, metrics: [metric], now: Date(), usageEnabled: true, resetEnabled: true)
        XCTAssertNotNil(policy.counters["gemini/seven_day"])
        XCTAssertNil(policy.counters["claude/seven_day"])
        policy.forget(.gemini)
        XCTAssertTrue(policy.counters.isEmpty)
    }

    @MainActor
    func testConnectionAndSettingsControlsFitInBothLanguages() throws {
        let vm = UsageViewModel(autoStart: false)
        let settings = AppSettings.shared
        let theme = ThemeStore()
        let language = LanguageStore.shared
        let original = (settings.showGemini, language.current, theme.current)
        defer { settings.showGemini = original.0; language.current = original.1; theme.current = original.2 }
        settings.showGemini = true
        let output = URL(fileURLWithPath: "/private/tmp/ClaudeUsage-gemini-previews", isDirectory: true)
        try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
        XCTAssertNotNil(Bundle.main.url(forResource: "GeminiConnectionHelp", withExtension: "html"))
        XCTAssertNotNil(ProviderBrandIconLoader.image(for: .gemini, colorScheme: .light))
        for lang in AppLanguage.allCases {
            language.current = lang
            let views: [(String, AnyView, CGFloat)] = [
                ("connect", AnyView(GeminiConnectionView().environmentObject(vm)), 470),
                ("services", AnyView(ServiceVisibilityRow().environmentObject(settings).environmentObject(theme)
                    .padding(20).frame(width: 420)), 420),
                ("tokens", AnyView(TodayTokensView().environmentObject(vm).environmentObject(settings)
                    .environmentObject(theme).environmentObject(language)), 310)
            ]
            for (name, view, width) in views {
                let host = NSHostingView(rootView: view)
                host.appearance = NSAppearance(named: .darkAqua)
                host.layoutSubtreeIfNeeded()
                let size = host.fittingSize
                XCTAssertEqual(size.width, width, accuracy: 1)
                if name == "connect" { XCTAssertEqual(size.height, 560, accuracy: 1) }
                else if name == "tokens" { XCTAssertEqual(size.height, 520, accuracy: 1) }
                else { XCTAssertLessThan(size.height, 400) }
                host.frame = NSRect(origin: .zero, size: size)
                host.layoutSubtreeIfNeeded()
                let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
                host.cacheDisplay(in: host.bounds, to: bitmap)
                let png = try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
                try png.write(to: output.appendingPathComponent("\(name)-\(lang.rawValue).png"))
            }
        }
    }

    @MainActor
    func testRenderAllThemesAndLayoutsWithThirdProvider() throws {
        let settings = AppSettings.shared
        let theme = ThemeStore()
        let language = LanguageStore.shared
        let saved = (settings.showClaude, settings.showCodex, settings.showGemini, settings.widgetLayoutMode,
                     settings.usagePetEnabled, settings.mimoAnimationMode, theme.current, language.current)
        defer {
            settings.showClaude = true; settings.showCodex = saved.1; settings.showGemini = saved.2; settings.showClaude = saved.0
            settings.widgetLayoutMode = saved.3; settings.usagePetEnabled = saved.4; settings.mimoAnimationMode = saved.5
            theme.current = saved.6; language.current = saved.7
        }
        settings.showClaude = true; settings.showCodex = true; settings.showGemini = true
        settings.usagePetEnabled = true; settings.mimoAnimationMode = .still
        let output = URL(fileURLWithPath: "/private/tmp/ClaudeUsage-gemini-previews", isDirectory: true)
        try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
        let history = UsageHistoryStore(fileURL: output.appendingPathComponent("history.json"))
        let vm = UsageViewModel(autoStart: false)
        vm.state = .loaded(.init(organization: .init(uuid: "fixture", name: nil, capabilities: ["claude_max"], rateLimitTier: "ultra"),
                                 usage: .init(sevenDay: .init(utilization: 42, resetsAt: Date().addingTimeInterval(86_400)))))
        vm.openAIState = .loaded(try JSONDecoder().decode(OpenAIUsageData.self, from: Data("""
        {"plan_type":"pro","rate_limit":{"primary_window":{"used_percent":31,"reset_after_seconds":3600,"limit_window_seconds":18000},
        "secondary_window":{"used_percent":17,"reset_after_seconds":400000,"limit_window_seconds":604800}}}
        """.utf8)))
        vm.geminiState = .loaded(.init(fiveHour: .init(utilization: 1, resetsAt: Date().addingTimeInterval(3600)),
                                      weekly: .init(utilization: 2, resetsAt: Date().addingTimeInterval(80_000)), subscriptionTier: "TIER1"))
        for kind in ThemeKind.allCases {
            theme.current = kind
            for lang in AppLanguage.allCases {
                language.current = lang
                for layout in WidgetLayoutMode.allCases {
                    settings.widgetLayoutMode = layout
                    let providers: [WidgetProvider?] = layout == .separate ? [.claude, .openAI, .gemini] : [nil]
                    for provider in providers {
                        let root = WidgetView(provider: provider).environmentObject(vm).environmentObject(settings)
                            .environmentObject(theme).environmentObject(language).environmentObject(history)
                        let host = NSHostingView(rootView: root)
                        host.layoutSubtreeIfNeeded()
                        let size = host.fittingSize
                        XCTAssertEqual(size.width, layout == .horizontal ? 716 : 240, accuracy: 1)
                        XCTAssertGreaterThan(size.height, 100)
                        XCTAssertLessThan(size.height, 900)
                        host.frame = NSRect(origin: .zero, size: size)
                        host.layoutSubtreeIfNeeded()
                        let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
                        host.cacheDisplay(in: host.bounds, to: bitmap)
                        let png = try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
                        XCTAssertGreaterThan(png.count, 5_000)
                        try png.write(to: output.appendingPathComponent("\(kind.rawValue)-\(layout.rawValue)-\(provider?.rawValue ?? "all")-\(lang.rawValue).png"))
                    }
                }
            }
        }
        settings.showGemini = false
        settings.widgetLayoutMode = .horizontal
        let oldHost = NSHostingView(rootView: WidgetView().environmentObject(vm).environmentObject(settings)
            .environmentObject(theme).environmentObject(language).environmentObject(history))
        XCTAssertEqual(oldHost.fittingSize.width, 480, accuracy: 1)
    }
}

// Synthetic shape of the authorized 2026-11-25 response; no account data or server text.
enum GeminiAuthErrorFixture {
    // Synthetic shape of the 2026-11-27 mixed-error response, without server text or account data.
    static func mixedData(usage: Any = NSNull(), usageCode: Int = 7, authCode: Any = 16,
                          usagePath: Any = ["viewer", "rpcs", "getUsageInfo"],
                          authPath: Any = ["viewer", "auxiliary", "rpcs", "lookup"]) throws -> Data {
        try JSONSerialization.data(withJSONObject: [[
            "data": ["viewer": ["rpcs": ["getUsageInfo": usage]]],
            "errors": [
                ["path": usagePath, "extensions": ["status": ["code": usageCode]]],
                ["path": authPath, "extensions": ["status": ["code": authCode]]]
            ]
        ]])
    }

    static func data(usage: Any = NSNull(), code: Any = 16,
                     path: [String]? = ["viewer", "rpcs", "getUsageInfo"]) throws -> Data {
        var error: [String: Any] = ["extensions": ["status": ["code": code]]]
        if let path { error["path"] = path }
        return try JSONSerialization.data(withJSONObject: [[
            "data": ["viewer": ["rpcs": ["getUsageInfo": usage]]], "errors": [error], "path": []
        ]])
    }
}

private final class GeminiFixtureProtocol: URLProtocol {
    static var status = 200
    static var body = Data("fixture".utf8)
    static var headers: [String: String] = [:]
    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
    override func startLoading() {
        let response = HTTPURLResponse(url: request.url!, statusCode: Self.status, httpVersion: nil, headerFields: Self.headers)!
        client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
        client?.urlProtocol(self, didLoad: Self.body)
        client?.urlProtocolDidFinishLoading(self)
    }
    override func stopLoading() {}
}
