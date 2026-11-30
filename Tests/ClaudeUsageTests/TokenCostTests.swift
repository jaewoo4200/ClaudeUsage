import XCTest
import SwiftUI
@testable import ClaudeUsage

final class TokenCostTests: XCTestCase {
    private let now = ISO8601DateFormatter().date(from: "2026-11-24T03:00:00Z")!

    func testCodexCachedAndReasoningTokensAreNotCountedTwice() throws {
        let counts = try XCTUnwrap(PricedTokenCounts.codex([
            "input_tokens": 100_000, "cached_input_tokens": 80_000, "cache_write_input_tokens": 0,
            "output_tokens": 10_000, "reasoning_output_tokens": 8_000
        ]))
        XCTAssertEqual(counts.input, 20_000)
        XCTAssertEqual(TokenCostPricing.cost(model: "gpt-6.1-sol", counts: counts, at: now)!, 0.148, accuracy: 0.000001)
        XCTAssertNil(PricedTokenCounts.codex(["input_tokens": 10, "cached_input_tokens": 11, "output_tokens": 1]))
        XCTAssertNil(PricedTokenCounts.codex(["input_tokens": true, "output_tokens": 1]))
        XCTAssertNil(PricedTokenCounts.codex(["input_tokens": 10, "output_tokens": -1]))
        XCTAssertNil(PricedTokenCounts.codex(["input_tokens": 10, "output_tokens": 1, "cache_write_input_tokens": 5]))
    }

    func testClaudeCacheLifetimesAndUnknownCounts() throws {
        let usage: [String: Any] = ["input_tokens": 100, "output_tokens": 200,
            "cache_read_input_tokens": 1_000, "cache_creation_input_tokens": 300,
            "cache_creation": ["ephemeral_5m_input_tokens": 100, "ephemeral_1h_input_tokens": 200]]
        let counts = try XCTUnwrap(PricedTokenCounts.claude(usage))
        XCTAssertEqual(TokenCostPricing.cost(model: "claude-opus-5-5", counts: counts, at: now)!, 0.0067, accuracy: 0.000001)
        var missing = usage
        missing.removeValue(forKey: "cache_creation")
        XCTAssertNil(PricedTokenCounts.claude(missing))
        missing["cache_creation_input_tokens"] = 0
        XCTAssertNotNil(PricedTokenCounts.claude(missing))
        missing["input_tokens"] = 1.5
        XCTAssertNil(PricedTokenCounts.claude(missing))
    }

    func testKnownModelsLongContextAndPromotionBoundary() throws {
        let counts = PricedTokenCounts(input: 300_000, output: 1_000, cacheRead: 0, cacheWriteShort: 0, cacheWriteLong: 0)
        XCTAssertEqual(TokenCostPricing.cost(model: "gpt-6.1-sol", counts: counts, at: now)!, 1.215, accuracy: 0.000001)
        XCTAssertNil(TokenCostPricing.cost(model: "codex-auto-review", counts: counts, at: now))
        XCTAssertNil(TokenCostPricing.cost(model: "gpt-6.1-sol-unknown", counts: counts, at: now))
        XCTAssertNotNil(TokenCostPricing.cost(model: "claude-opus-5-5-20261101", counts: counts, at: now))
        let expired = ISO8601DateFormatter().date(from: "2026-12-01T00:00:00Z")!
        XCTAssertNil(TokenCostPricing.cost(model: "gpt-5.6-sol", counts: counts, at: expired))
        XCTAssertNotNil(TokenCostPricing.cost(model: "gpt-5.6-sol", counts: counts, at: expired.addingTimeInterval(-1)))
    }

    func testUnavailableCostIsNotZeroAndCacheExpiresAtMidnight() {
        var estimate = TokenCostEstimate(updatedAt: now)
        estimate.include(nil)
        XCTAssertNil(estimate.availableUSD)
        XCTAssertEqual(estimate.unpricedRecords, 1)
        estimate.include(0)
        XCTAssertEqual(estimate.availableUSD, 0)
        XCTAssertNil(estimate.current(on: now.addingTimeInterval(86_400)))
        XCTAssertEqual(TokenCostEstimate.display(0.001), "< $0.01")
    }

    func testCodexRequestRecordsDeduplicateAndUseEachTurnModel() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        let first = request(id: "one", turn: "a")
        let rows = [context("a", "gpt-6.1-sol"), first, first,
                    context("b", "gpt-6-astra"), request(id: "two", turn: "b"),
                    request(id: "three", turn: "unknown")]
        try write(rows, root: root, path: "sessions/old-date/session.jsonl")
        try write([context("a", "gpt-6.1-sol"), first], root: root, path: "archived_sessions/copy.jsonl")
        let result = try XCTUnwrap(CodexLocalCostService.scan(now: now, rootURL: root))
        XCTAssertEqual(result.pricedRecords, 2)
        XCTAssertEqual(result.unpricedRecords, 1)
        XCTAssertEqual(result.availableUSD!, 0.18, accuracy: 0.000001)
    }

    func testCodexIgnoresYesterdayAndNeverPricesCumulativeCounts() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        var yesterday = request(id: "yesterday", turn: "a")
        yesterday["timestamp"] = ISO8601DateFormatter().string(from: now.addingTimeInterval(-86_400))
        let legacy: [String: Any] = ["type": "event_msg", "timestamp": timestamp,
            "payload": ["type": "token_count", "info": ["total_token_usage": ["input_tokens": 9_000_000]]]]
        try write([context("a", "gpt-6.1-sol"), yesterday, legacy], root: root, path: "sessions/a.jsonl")
        let result = try XCTUnwrap(CodexLocalCostService.scan(now: now, rootURL: root))
        XCTAssertNil(result.availableUSD)
        XCTAssertTrue(result.incompleteScan)
    }

    func testCodexMetadataDecoderIgnoresContentAndKeepsInvalidUsageUnpriced() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        var turn = context("a", "gpt-6.1-sol")
        var payload = try XCTUnwrap(turn["payload"] as? [String: Any])
        payload["instructions"] = String(repeating: "unused tool output ", count: 20_000)
        turn["payload"] = payload
        var rows = [turn, request(id: "valid", turn: "a")]
        for (index, invalid) in [true, 1.5, NSNull(), -1, "invalid"].enumerated() {
            var row = request(id: "invalid-\(index)", turn: "a")
            var body = try XCTUnwrap(row["payload"] as? [String: Any])
            body["usage"] = ["input_tokens": 10_000, "output_tokens": 1_000, "cached_input_tokens": invalid]
            row["payload"] = body
            rows.append(row)
        }
        rows.append(["type": "response_item", "timestamp": timestamp,
                     "payload": ["content": ["type": "token_usage_record", "text": "not a billable record"]]])
        try write(rows, root: root, path: "sessions/metadata.jsonl")
        let estimate = try XCTUnwrap(CodexLocalCostService.scan(now: now, rootURL: root))
        XCTAssertEqual(estimate.pricedRecords, 1)
        XCTAssertEqual(estimate.unpricedRecords, 5)
        XCTAssertEqual(estimate.usd, 0.03, accuracy: 0.000001)
    }

    func testClaudeStreamingUpdatesReplaceRatherThanAddCost() async throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        func row(_ output: Int) -> [String: Any] {
            ["timestamp": timestamp, "requestId": "request", "message": ["id": "message", "model": "claude-opus-5-5",
                "usage": ["input_tokens": 100, "output_tokens": output]]]
        }
        try write([row(10), row(20), row(10)], root: root, path: "project/session.jsonl")
        let fetched = await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: root)
        let result = try XCTUnwrap(fetched)
        XCTAssertEqual(result.todayTokens, 120)
        XCTAssertEqual(result.estimatedCost?.pricedRecords, 1)
        XCTAssertEqual(result.estimatedCost!.usd, 0.0008, accuracy: 0.000001)
    }

    func testLineReaderRecoversAfterOversizeLineAndMissingRootStaysUnavailable() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        let file = root.appendingPathComponent("lines.jsonl")
        var data = Data(repeating: 65, count: 4 * 1_024 * 1_024 + 1)
        data.append(Data("\nok\nlast".utf8))
        try data.write(to: file)
        var lines: [String] = []
        XCTAssertFalse(LocalUsageLogReader.forEachLine(in: file) { lines.append(String(decoding: $0, as: UTF8.self)) })
        XCTAssertEqual(lines, ["ok", "last"])
        XCTAssertNil(CodexLocalCostService.scan(now: now, rootURL: root))
    }

    @MainActor
    func testCostSectionRendersBothLanguagesAndEveryTheme() throws {
        let vm = UsageViewModel(autoStart: false)
        let settings = AppSettings.shared
        let language = LanguageStore.shared
        let theme = ThemeStore()
        let saved = (settings.showClaude, settings.showCodex, settings.usageHistoryEnabled, language.current)
        defer {
            settings.showClaude = saved.0; settings.showCodex = saved.1
            settings.usageHistoryEnabled = saved.2; language.current = saved.3
        }
        settings.showClaude = true; settings.showCodex = true; settings.usageHistoryEnabled = true
        vm.claudeLocalTokenUsage = .init(todayTokens: 1_000, updatedAt: Date(), estimatedCost:
            .init(usd: 12.34, pricedRecords: 10, unpricedRecords: 2, updatedAt: Date()))
        vm.codexLocalCost = .init(usd: 23.45, pricedRecords: 20, unpricedRecords: 3, updatedAt: Date())
        for kind in ThemeKind.allCases {
            theme.current = kind
            for lang in AppLanguage.allCases {
                language.current = lang
                let host = NSHostingView(rootView: TodayTokenCostSection().environmentObject(vm).environmentObject(settings)
                    .environmentObject(theme).environmentObject(language).padding(16).frame(width: 310)
                    .foregroundStyle(theme.current.tokens.textPrimary).background(theme.current.tokens.bg))
                host.appearance = NSAppearance(named: .aqua)
                host.layoutSubtreeIfNeeded()
                host.frame = NSRect(origin: .zero, size: host.fittingSize)
                XCTAssertLessThan(host.fittingSize.height, 360)
                host.layoutSubtreeIfNeeded()
                let bitmap = try XCTUnwrap(host.bitmapImageRepForCachingDisplay(in: host.bounds))
                host.cacheDisplay(in: host.bounds, to: bitmap)
                try XCTUnwrap(bitmap.representation(using: .png, properties: [:]))
                    .write(to: URL(fileURLWithPath: "/private/tmp/ClaudeUsage-cost-\(kind.rawValue)-\(lang.rawValue).png"))
            }
        }
    }

    private var timestamp: String { ISO8601DateFormatter().string(from: now.addingTimeInterval(-60)) }
    private func temporaryDirectory() -> URL { FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString) }
    private func context(_ turn: String, _ model: String) -> [String: Any] {
        ["type": "turn_context", "timestamp": timestamp, "payload": ["turn_id": turn, "model": model]]
    }
    private func request(id: String, turn: String) -> [String: Any] {
        ["type": "token_usage_record", "timestamp": timestamp, "payload": ["turn_id": turn, "response_id": id,
            "usage": ["input_tokens": 10_000, "cached_input_tokens": 0, "output_tokens": 1_000, "reasoning_output_tokens": 900],
            "thread_token_usage": ["input_tokens": 9_000_000]]]
    }
    private func write(_ rows: [[String: Any]], root: URL, path: String) throws {
        let url = root.appendingPathComponent(path)
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        var data = Data()
        for row in rows { data.append(try JSONSerialization.data(withJSONObject: row)); data.append(10) }
        try data.write(to: url)
    }
}
