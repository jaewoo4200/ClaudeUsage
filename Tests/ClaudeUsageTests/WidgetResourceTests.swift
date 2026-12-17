import AppKit
import Darwin
import SwiftUI
import XCTest
@testable import ClaudeUsage

final class WidgetResourceTests: XCTestCase {
    @MainActor
    func testProfileVisibleAndHiddenWidget() async throws {
        guard ProcessInfo.processInfo.environment["CLAUDE_USAGE_PROFILE"] == "1" else {
            throw XCTSkip("Opt-in local UI-only resource measurement")
        }
        let settings = AppSettings.shared
        let theme = ThemeStore.shared
        let original = (settings.widgetLayoutMode, settings.usagePetEnabled, settings.mimoAnimationMode,
                        settings.companionKind, settings.usageHistoryEnabled, settings.showClaude,
                        settings.showCodex, settings.widgetBreakdownPinned, theme.current,
                        settings.floatingWidgetVisible)
        let position = UserDefaults.standard.object(forKey: "widget.position")
        let originalGemini = settings.showGemini
        let delegate = AppDelegate()
        defer {
            delegate.hideWidget()
            settings.widgetLayoutMode = original.0
            settings.usagePetEnabled = original.1
            settings.mimoAnimationMode = original.2
            settings.companionKind = original.3
            settings.usageHistoryEnabled = original.4
            settings.showClaude = true
            settings.showCodex = original.6
            settings.showGemini = originalGemini
            settings.showClaude = original.5
            settings.widgetBreakdownPinned = original.7
            theme.current = original.8
            settings.floatingWidgetVisible = original.9
            UserDefaults.standard.set(position, forKey: "widget.position")
        }
        settings.widgetLayoutMode = .horizontal
        settings.usagePetEnabled = true
        settings.mimoAnimationMode = .automatic
        settings.companionKind = .mimo
        settings.usageHistoryEnabled = false
        settings.showClaude = true
        settings.showCodex = true
        settings.showGemini = false
        settings.widgetBreakdownPinned = false
        theme.current = ProcessInfo.processInfo.environment["CLAUDE_USAGE_PROFILE_THEME"]
            .flatMap(ThemeKind.init(rawValue:)) ?? .daangn
        let vm = UsageViewModel(autoStart: false)
        let now = Date()
        let weeklyOnly = ProcessInfo.processInfo.environment["CLAUDE_USAGE_PROFILE_WEEKLY"] == "1"
        vm.state = .loaded(AccountSnapshot(
            organization: .init(uuid: "profile-fixture", name: nil, capabilities: ["claude_max"], rateLimitTier: "max_20x"),
            usage: .init(fiveHour: weeklyOnly ? nil : .init(utilization: 58, resetsAt: now.addingTimeInterval(9_000)),
                         sevenDay: .init(utilization: 18, resetsAt: now.addingTimeInterval(300_000)),
                         sevenDayFable: .init(utilization: 24, resetsAt: now.addingTimeInterval(300_000)))
        ))
        vm.openAIState = .loaded(OpenAIUsageData(
            planType: "pro", rateLimit: .init(
                primaryWindow: weeklyOnly ? nil : .init(usedPercent: 42, resetAt: nil, resetAfterSeconds: 5_400, limitWindowSeconds: 18_000),
                secondaryWindow: .init(usedPercent: 28, resetAt: nil, resetAfterSeconds: 400_000, limitWindowSeconds: 604_800)
            ), codeReviewRateLimit: nil, additionalRateLimits: []
        ))
        await measureCPU(phase: "opening-\(theme.current.rawValue)", duration: 3) {
            delegate.showWidget(viewModel: vm)
        }
        func mimoViews(in view: NSView) -> [MimoLayerView] {
            (view as? MimoLayerView).map { [$0] } ?? view.subviews.flatMap { mimoViews(in: $0) }
        }
        let content = try XCTUnwrap(delegate.widgetWindows[.combined]?.contentView)
        let animatedMimo = try XCTUnwrap(mimoViews(in: content).first)
        XCTAssertFalse(animatedMimo.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        if let value = ProcessInfo.processInfo.environment["CLAUDE_USAGE_PREVIEW_SECONDS"],
           let duration = Double(value), duration > 0 {
            let panel = try XCTUnwrap(delegate.widgetWindows[.combined])
            panel.title = "ClaudeUsage Widget Preview"
            panel.center()
            print("[WidgetPreview] initial=\(panel.frame)")
            try await Task.sleep(nanoseconds: UInt64(min(duration, 180) * 1_000_000_000))
            print("[WidgetPreview] final=\(panel.frame) visible=\(panel.isVisible) dragging=\(panel.isDraggingWidget)")
            return
        }
        await measureCPU(phase: "visible-auto")
        settings.mimoAnimationMode = .still
        await measureCPU(phase: "visible-still")
        delegate.hideWidget()
        await measureCPU(phase: "hidden")

        // A retained AppKit host exercises the dropdown content, not MenuBarExtra's private lifecycle.
        guard ProcessInfo.processInfo.environment["CLAUDE_USAGE_PROFILE_DROPDOWN"] == "1" else { return }
        settings.mimoAnimationMode = .automatic
        let window = NSWindow(contentRect: NSRect(x: 100, y: 100, width: 360, height: 640),
                              styleMask: [.titled], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        defer { window.contentView = nil; window.close() }
        await measureCPU(phase: "dropdown-opening", duration: 3) {
            window.contentView = NSHostingView(rootView: MenuBarContentView()
                .environmentObject(vm).environmentObject(delegate).environmentObject(settings)
                .environmentObject(theme).environmentObject(LanguageStore.shared)
                .environmentObject(UsageHistoryStore.shared))
            window.orderFrontRegardless()
        }
        await measureCPU(phase: "dropdown-visible-auto")
        let dropdownContent = try XCTUnwrap(window.contentView)
        let dropdownMimo = try XCTUnwrap(mimoViews(in: dropdownContent).first)
        XCTAssertFalse(dropdownMimo.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        let artworkRevision = dropdownMimo.artworkRevision
        window.orderOut(nil)
        await measureCPU(phase: "dropdown-hidden-retained")
        if ProcessInfo.processInfo.environment["CLAUDE_USAGE_EXPECT_HIDDEN_PAUSE"] == "1" {
            XCTAssertTrue(dropdownMimo.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        }
        window.orderFrontRegardless()
        await measureCPU(phase: "dropdown-reopened-auto")
        XCTAssertFalse(dropdownMimo.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        XCTAssertEqual(dropdownMimo.artworkRevision, artworkRevision)
    }

    @MainActor
    private func measureCPU(phase: String, duration: TimeInterval = 12, action: () -> Void = {}) async {
        try? await Task.sleep(nanoseconds: 1_000_000_000)
        var before = rusage(), after = rusage()
        getrusage(RUSAGE_SELF, &before)
        let start = ProcessInfo.processInfo.systemUptime
        action()
        try? await Task.sleep(nanoseconds: UInt64(duration * 1_000_000_000))
        let elapsed = ProcessInfo.processInfo.systemUptime - start
        getrusage(RUSAGE_SELF, &after)
        func seconds(_ value: timeval) -> Double { Double(value.tv_sec) + Double(value.tv_usec) / 1_000_000 }
        let cpu = seconds(after.ru_utime) + seconds(after.ru_stime) - seconds(before.ru_utime) - seconds(before.ru_stime)
        print(String(format: "[WidgetProfile] %@ cpu=%.3f%% wall=%.2fs peakRSS=%.1fMiB", phase,
                     cpu / elapsed * 100, elapsed, Double(after.ru_maxrss) / 1_048_576))
    }
}
