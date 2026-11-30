import AppKit
import SwiftUI
import XCTest
@testable import ClaudeUsage

final class UsagePresentationTests: XCTestCase {
    @MainActor
    func testGeminiRecoveryFeedbackAcrossThemesLanguagesAndLayouts() throws {
        let settings = AppSettings.shared
        let language = LanguageStore.shared
        let theme = ThemeStore()
        let saved = (settings.showClaude, settings.showCodex, settings.showGemini,
                     settings.widgetLayoutMode, settings.usagePetEnabled, language.current)
        defer {
            settings.showClaude = true
            settings.showCodex = saved.1; settings.showGemini = saved.2; settings.showClaude = saved.0
            settings.widgetLayoutMode = saved.3; settings.usagePetEnabled = saved.4; language.current = saved.5
        }
        settings.showGemini = true
        settings.showClaude = false; settings.showCodex = false
        settings.usagePetEnabled = false
        let vm = UsageViewModel(autoStart: false)
        let usage = GeminiUsageData(fiveHour: .init(utilization: 12, resetsAt: Date().addingTimeInterval(3600)),
                                    weekly: .init(utilization: 34, resetsAt: Date().addingTimeInterval(86_400)),
                                    subscriptionTier: "TIER1")
        vm.geminiLastUpdated = Date().addingTimeInterval(-300)
        let directory = URL(fileURLWithPath: "/private/tmp/ClaudeUsage-build33-previews")
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        let history = UsageHistoryStore(fileURL: directory.appendingPathComponent("history.json"))
        let appDelegate = AppDelegate()
        for kind in ThemeKind.allCases {
            theme.current = kind
            for lang in AppLanguage.allCases {
                language.current = lang
                for reconnecting in [true, false] {
                    vm.geminiState = reconnecting ? .reconnecting(usage)
                        : .stale(usage, message: GeminiUsageError.automaticReconnectNeedsAction.message, loginRequired: true)
                    for layout in WidgetLayoutMode.allCases {
                        settings.widgetLayoutMode = layout
                        let views: [(String, AnyView, CGFloat)] = [
                            ("widget-\(layout.rawValue)", AnyView(WidgetView()), 240),
                            ("menu-\(layout.rawValue)", AnyView(MenuBarContentView()), 360)
                        ]
                        for (name, view, width) in views {
                            let host = NSHostingView(rootView: view.environmentObject(vm).environmentObject(settings)
                                .environmentObject(theme).environmentObject(language).environmentObject(history)
                                .environmentObject(appDelegate))
                            host.appearance = NSAppearance(named: kind == .aura ? .darkAqua : .aqua)
                            host.layoutSubtreeIfNeeded()
                            let size = host.fittingSize
                            XCTAssertEqual(size.width, width, accuracy: 1)
                            XCTAssertGreaterThan(size.height, 100)
                            XCTAssertLessThan(size.height, 660)
                            host.frame = NSRect(origin: .zero, size: size)
                            host.layoutSubtreeIfNeeded()
                            let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
                            host.cacheDisplay(in: host.bounds, to: bitmap)
                            let png = try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
                            XCTAssertGreaterThan(png.count, 5_000)
                            try png.write(to: directory.appendingPathComponent(
                                "\(name)-\(kind.rawValue)-\(lang.rawValue)-\(reconnecting ? "reconnecting" : "failed").png"))
                        }
                    }
                }
                let details = NSHostingView(rootView: GeminiConnectionDetails().environmentObject(vm))
                details.layoutSubtreeIfNeeded()
                let size = details.fittingSize
                XCTAssertEqual(size.width, 280, accuracy: 1)
                XCTAssertLessThan(size.height, 320)
                details.frame = NSRect(origin: .zero, size: size)
                details.layoutSubtreeIfNeeded()
                let bitmap = try XCTUnwrap(details.bitmapImageRepForCachingDisplay(in: details.bounds))
                details.cacheDisplay(in: details.bounds, to: bitmap)
                try XCTUnwrap(bitmap.representation(using: .png, properties: [:])).write(
                    to: directory.appendingPathComponent("details-\(kind.rawValue)-\(lang.rawValue).png"))
            }
        }
    }

    @MainActor
    func testGeminiWidgetDimensionsStayFixedDuringRecoveryAndFailure() throws {
        let settings = AppSettings.shared
        let language = LanguageStore.shared
        let theme = ThemeStore()
        let saved = (settings.showClaude, settings.showCodex, settings.showGemini,
                     settings.widgetLayoutMode, settings.usagePetEnabled, language.current)
        defer {
            settings.showClaude = true
            settings.showCodex = saved.1; settings.showGemini = saved.2; settings.showClaude = saved.0
            settings.widgetLayoutMode = saved.3; settings.usagePetEnabled = saved.4; language.current = saved.5
        }
        settings.showClaude = true; settings.showCodex = true; settings.showGemini = true
        settings.usagePetEnabled = false
        let vm = UsageViewModel(autoStart: false)
        let usage = GeminiUsageData(fiveHour: .init(utilization: 12, resetsAt: nil),
                                    weekly: .init(utilization: 34, resetsAt: nil), subscriptionTier: "TIER1")
        vm.geminiLastUpdated = Date()
        vm.state = .loaded(.init(organization: .init(uuid: "fixture", name: nil, capabilities: [], rateLimitTier: "ultra"),
                                usage: .init(sevenDay: .init(utilization: 42, resetsAt: nil))))
        vm.openAIState = .loaded(try JSONDecoder().decode(OpenAIUsageData.self, from: Data("""
        {"plan_type":"pro","rate_limit":{"secondary_window":{"used_percent":31,"reset_after_seconds":3600,"limit_window_seconds":604800}}}
        """.utf8)))
        let history = UsageHistoryStore(fileURL: URL(fileURLWithPath: "/private/tmp/ClaudeUsage-build33-unused-history.json"))
        for kind in ThemeKind.allCases {
            theme.current = kind
            for lang in AppLanguage.allCases {
                language.current = lang
                for layout in WidgetLayoutMode.allCases {
                    settings.widgetLayoutMode = layout
                    let providers: [WidgetProvider?] = layout == .separate || layout == .paged ? [.gemini] : [nil]
                    for provider in providers {
                        vm.geminiState = .loaded(usage)
                        let host = NSHostingView(rootView: WidgetView(provider: provider).environmentObject(vm)
                            .environmentObject(settings).environmentObject(theme).environmentObject(language)
                            .environmentObject(history))
                        host.layoutSubtreeIfNeeded()
                        let original = host.fittingSize
                        host.frame = NSRect(origin: .zero, size: original)
                        for state: UsageViewModel.GeminiState in [
                            .reconnecting(usage),
                            .stale(usage, message: GeminiUsageError.automaticReconnectNeedsAction.message, loginRequired: true),
                            .stale(usage, message: GeminiUsageError.network.message, loginRequired: false),
                            .loaded(usage)
                        ] {
                            vm.geminiState = state
                            RunLoop.main.run(until: Date().addingTimeInterval(0.01))
                            host.layoutSubtreeIfNeeded()
                            XCTAssertEqual(host.fittingSize.width, original.width, accuracy: 0.5, "\(kind)/\(lang)/\(layout)")
                            XCTAssertEqual(host.fittingSize.height, original.height, accuracy: 0.5, "\(kind)/\(lang)/\(layout)")
                            XCTAssertEqual(vm.geminiDisplayMetrics.count, 2)
                        }
                    }
                }
            }
        }
    }

    @MainActor
    func testGeminiStatusTooltipDistinguishesCachedAndMissingUsage() throws {
        let vm = UsageViewModel(autoStart: false)
        let usage = GeminiUsageData(fiveHour: nil, weekly: .init(utilization: 34, resetsAt: nil), subscriptionTier: "TIER1")
        let language = LanguageStore.shared
        let saved = language.current
        defer { language.current = saved }
        for lang in AppLanguage.allCases {
            language.current = lang
            vm.geminiLastUpdated = Date()
            vm.geminiState = .reconnecting(usage)
            XCTAssertTrue(vm.geminiStatusHelp.contains("gemini_reconnecting".l))
            XCTAssertTrue(vm.geminiStatusHelp.contains(try XCTUnwrap(vm.geminiLastUpdatedText)))
            vm.geminiState = .stale(usage, message: "fixture", loginRequired: true)
            XCTAssertTrue(vm.geminiStatusHelp.contains("gemini_stale".l))
            vm.geminiState = .error("fixture")
            vm.geminiLastUpdated = nil
            XCTAssertEqual(vm.geminiStatusText, "load_failed".l)
            XCTAssertFalse(vm.geminiStatusHelp.contains("gemini_stale".l))
            XCTAssertNil(vm.geminiLastUpdatedText)
        }
    }

    @MainActor
    func testAccountBadgeAndHistoryCostsAcrossThemesAndLanguages() throws {
        let settings = AppSettings.shared
        let language = LanguageStore.shared
        let theme = ThemeStore()
        let saved = (settings.showClaude, settings.showCodex, settings.showGemini,
                     settings.usageHistoryEnabled, language.current)
        defer {
            settings.showClaude = true
            settings.showCodex = saved.1; settings.showGemini = saved.2; settings.showClaude = saved.0
            settings.usageHistoryEnabled = saved.3; language.current = saved.4
        }
        settings.showClaude = true; settings.showCodex = true; settings.showGemini = true
        settings.usageHistoryEnabled = true
        let vm = UsageViewModel(autoStart: false)
        vm.geminiState = .loaded(.init(fiveHour: nil, weekly: .init(utilization: 2, resetsAt: nil), subscriptionTier: "TIER1"))
        vm.claudeLocalTokenUsage = .init(todayTokens: 1_000, updatedAt: Date(), estimatedCost:
            .init(usd: 12.34, pricedRecords: 10, unpricedRecords: 2, updatedAt: Date()))
        vm.codexLocalCost = .init(usd: 23.45, pricedRecords: 20, unpricedRecords: 3, updatedAt: Date())
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("ClaudeUsage-build28-previews")
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        let historyURL = directory.appendingPathComponent(UUID().uuidString + ".json")
        defer { try? FileManager.default.removeItem(at: historyURL) }
        let history = UsageHistoryStore(fileURL: historyURL, minimumSampleInterval: 0)
        for index in 0..<90 {
            history.record(.init(claudeFiveHour: nil, claudeWeekly: 20 + Double(index) / 2,
                                 claudeModelMaximum: nil, openAIFiveHour: 15 + Double(index) / 3,
                                 openAIWeekly: 10, openAIModelMaximum: nil,
                                 claudeTodayTokens: nil, openAITodayTokens: nil,
                                 geminiFiveHour: 1, geminiWeekly: 2),
                           at: Date().addingTimeInterval(Double(index - 90) * 600), force: true)
        }
        func render<V: View>(_ view: V, name: String, size: CGSize) throws {
            let host = NSHostingView(rootView: view.environmentObject(vm).environmentObject(settings)
                .environmentObject(theme).environmentObject(language).environmentObject(history)
                .frame(width: size.width, height: size.height))
            host.appearance = NSAppearance(named: .aqua)
            host.frame = NSRect(origin: .zero, size: size)
            host.layoutSubtreeIfNeeded()
            XCTAssertLessThanOrEqual(host.fittingSize.width, size.width + 1)
            XCTAssertLessThanOrEqual(host.fittingSize.height, size.height + 1)
            let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
            host.cacheDisplay(in: host.bounds, to: bitmap)
            let png = try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
            XCTAssertGreaterThan(png.count, 1_000)
            try png.write(to: directory.appendingPathComponent("\(name)-\(theme.current.rawValue)-\(language.current.rawValue).png"))
        }
        for kind in ThemeKind.allCases {
            theme.current = kind
            for lang in AppLanguage.allCases {
                language.current = lang
                try render(GeminiAccountRow().padding(12).background(theme.current.tokens.bg),
                           name: "account", size: .init(width: 420, height: 95))
                try render(UsageHistoryDashboardView(), name: "history", size: .init(width: 760, height: 900))
            }
        }
        theme.current = .aura
        language.current = .ko
        try render(UsageHistoryDashboardView(), name: "history-minimum", size: .init(width: 640, height: 480))
        for scope in UsageHistoryProviderScope.allCases {
            try render(TodayTokenCostSection(includesClaude: scope.includes(.claude), includesCodex: scope.includes(.codex))
                .padding(16).foregroundStyle(theme.current.tokens.textPrimary).background(theme.current.tokens.bg),
                       name: "cost-\(scope.rawValue)", size: .init(width: 400, height: 340))
        }
    }
}
