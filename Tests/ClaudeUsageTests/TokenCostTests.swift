import XCTest
import SwiftUI
import Darwin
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

    func testProfileColdAndUnchangedLocalLogs() async throws {
        guard ProcessInfo.processInfo.environment["CLAUDE_USAGE_PROFILE_LOGS"] == "1" else {
            throw XCTSkip("Opt-in synthetic local log cache measurement")
        }
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        let claudeRoot = root.appendingPathComponent("claude")
        let codexRoot = root.appendingPathComponent("codex")
        for file in 0..<20 {
            var codexRows = [context("a", "gpt-6.1-sol")]
            var claudeRows: [[String: Any]] = []
            for record in 0..<15 {
                let id = "\(file)-\(record)"
                codexRows.append(["type": "response_item", "payload": ["text": String(repeating: "x", count: 65_536)]])
                codexRows.append(request(id: id, turn: "a"))
                claudeRows.append(["timestamp": timestamp, "requestId": id,
                                   "message": ["id": id, "model": "claude-opus-5-5",
                                               "content": String(repeating: "x", count: 65_536),
                                               "usage": ["input_tokens": 100, "output_tokens": 20]]])
            }
            try write(codexRows, root: codexRoot, path: "sessions/\(file).jsonl")
            try write(claudeRows, root: claudeRoot, path: "project/\(file).jsonl")
        }
        func measured<T>(_ phase: String, action: () async -> T) async -> T {
            var before = rusage(), after = rusage()
            getrusage(RUSAGE_SELF, &before)
            let start = ProcessInfo.processInfo.systemUptime
            let result = await action()
            let wall = ProcessInfo.processInfo.systemUptime - start
            getrusage(RUSAGE_SELF, &after)
            func seconds(_ value: timeval) -> Double { Double(value.tv_sec) + Double(value.tv_usec) / 1_000_000 }
            let cpu = seconds(after.ru_utime) + seconds(after.ru_stime) - seconds(before.ru_utime) - seconds(before.ru_stime)
            print(String(format: "[LocalUsageProfile] %@ cpu=%.6fs wall=%.6fs", phase, cpu, wall))
            return result
        }
        let codexCold = await measured("codex-cold") { CodexLocalCostService.scan(now: now, rootURL: codexRoot) }
        let codexWarm = await measured("codex-unchanged") { CodexLocalCostService.scan(now: now, rootURL: codexRoot) }
        XCTAssertEqual(codexCold, codexWarm)
        XCTAssertEqual(codexWarm?.pricedRecords, 300)
        let claudeCold = await measured("claude-cold") { await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: claudeRoot) }
        let claudeWarm = await measured("claude-unchanged") { await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: claudeRoot) }
        XCTAssertEqual(claudeCold, claudeWarm)
        XCTAssertEqual(claudeWarm?.todayTokens, 36_000)
        XCTAssertEqual(claudeWarm?.estimatedCost?.pricedRecords, 300)
    }

    func testParsedFileCacheReusesUnchangedFilesAndInvalidatesRewritesReplacementAndDay() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        let file = root.appendingPathComponent("usage.jsonl")
        try Data("one".utf8).write(to: file)
        let modified = try FileManager.default.attributesOfItem(atPath: file.path)[.modificationDate]
        let cache = LocalUsageFileCache<Int>()
        var reads = 0
        let day = Calendar.current.startOfDay(for: now)
        func read(_ date: Date = now) -> Int {
            cache.read(file, day: Calendar.current.startOfDay(for: date), now: date) {
                reads += 1
                return .init(value: reads, estimatedBytes: 100)
            }
        }
        XCTAssertEqual(read(), 1)
        XCTAssertEqual(read(now.addingTimeInterval(300)), 1)
        try Data("two".utf8).write(to: file)
        try FileManager.default.setAttributes([.modificationDate: try XCTUnwrap(modified)], ofItemAtPath: file.path)
        XCTAssertEqual(read(), 2, "Same-size rewrite with restored mtime must invalidate via ctime")
        try Data("tri".utf8).write(to: file, options: .atomic)
        try FileManager.default.setAttributes([.modificationDate: try XCTUnwrap(modified)], ofItemAtPath: file.path)
        XCTAssertEqual(read(), 3, "Replaced file identity must invalidate")
        try Data("longer".utf8).write(to: file)
        XCTAssertEqual(read(), 4)
        try Data().write(to: file)
        XCTAssertEqual(read(), 5)
        XCTAssertEqual(read(day.addingTimeInterval(86_400)), 6)
        try FileManager.default.removeItem(at: file)
        XCTAssertEqual(read(), 7)
        XCTAssertEqual(read(), 8, "Missing files must not be cached")
    }

    func testParsedFileCacheRejectsIncompleteFutureAndOversizedEntries() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        let file = root.appendingPathComponent("usage.jsonl")
        try Data("data".utf8).write(to: file)
        let cache = LocalUsageFileCache<Int>(byteLimit: 200, fileLimit: 1)
        let day = Calendar.current.startOfDay(for: now)
        var reads = 0
        func read(_ date: Date, complete: Bool = true, bytes: Int = 100) -> Int {
            cache.read(file, day: day, now: date) {
                reads += 1
                return .init(value: reads, estimatedBytes: bytes, complete: complete,
                             validUntil: now.addingTimeInterval(60))
            }
        }
        XCTAssertEqual(read(now, complete: false), 1)
        XCTAssertEqual(read(now, bytes: 300), 2)
        XCTAssertEqual(read(now), 3)
        XCTAssertEqual(read(now.addingTimeInterval(30)), 3)
        XCTAssertEqual(read(now.addingTimeInterval(60)), 4)
        XCTAssertEqual(read(now.addingTimeInterval(-1)), 5, "Clock rollback must reparse")
        let other = root.appendingPathComponent("other.jsonl")
        try Data("data".utf8).write(to: other)
        _ = cache.read(other, day: day, now: now) { .init(value: 10, estimatedBytes: 100) }
        XCTAssertEqual(read(now), 6, "File-count eviction must bound retained memory")
    }

    func testCachedCodexAggregationKeepsArchiveDedupAppendDeleteAndFutureRecords() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        let first = request(id: "one", turn: "a")
        let base = [context("a", "gpt-6.1-sol"), first]
        try write(base, root: root, path: "sessions/a.jsonl")
        func scan(_ date: Date = now) throws -> TokenCostEstimate {
            try XCTUnwrap(CodexLocalCostService.scan(now: date, rootURL: root))
        }
        XCTAssertEqual(try scan().pricedRecords, 1)
        XCTAssertEqual(try scan().pricedRecords, 1)
        try write(base, root: root, path: "archived_sessions/a.jsonl")
        XCTAssertEqual(try scan().pricedRecords, 1)
        try write(base + [request(id: "two", turn: "a")], root: root, path: "sessions/a.jsonl")
        XCTAssertEqual(try scan().pricedRecords, 2)
        try FileManager.default.removeItem(at: root.appendingPathComponent("sessions/a.jsonl"))
        XCTAssertEqual(try scan().pricedRecords, 1)
        var future = request(id: "future", turn: "a")
        future["timestamp"] = ISO8601DateFormatter().string(from: now.addingTimeInterval(60))
        try write(base + [future], root: root, path: "archived_sessions/a.jsonl")
        XCTAssertEqual(try scan().pricedRecords, 1)
        XCTAssertEqual(try scan(now.addingTimeInterval(60)).pricedRecords, 2)
        XCTAssertEqual(try scan(now.addingTimeInterval(86_400)).pricedRecords, 0)
    }

    func testCachedPartialLineIsReparsedWhenCompleted() throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        try write([context("a", "gpt-6.1-sol")], root: root, path: "sessions/a.jsonl")
        let url = root.appendingPathComponent("sessions/a.jsonl")
        let record = try JSONSerialization.data(withJSONObject: request(id: "partial", turn: "a"))
        let handle = try FileHandle(forWritingTo: url)
        defer { try? handle.close() }
        try handle.seekToEnd()
        try handle.write(contentsOf: record.prefix(record.count / 2))
        XCTAssertEqual(CodexLocalCostService.scan(now: now, rootURL: root)?.pricedRecords, 0)
        try handle.write(contentsOf: record.suffix(record.count - record.count / 2))
        try handle.write(contentsOf: Data([10]))
        XCTAssertEqual(CodexLocalCostService.scan(now: now, rootURL: root)?.pricedRecords, 1)
    }

    func testCachedClaudeAggregationKeepsStreamingDedupAndTruncation() async throws {
        let root = temporaryDirectory()
        defer { try? FileManager.default.removeItem(at: root) }
        func row(_ output: Int) -> [String: Any] {
            ["timestamp": timestamp, "requestId": "request", "message": ["id": "message", "model": "claude-opus-5-5",
                "usage": ["input_tokens": 100, "output_tokens": output]]]
        }
        try write([row(10)], root: root, path: "project/a.jsonl")
        var value = await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: root)
        XCTAssertEqual(value?.todayTokens, 110)
        value = await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: root)
        XCTAssertEqual(value?.todayTokens, 110)
        try write([row(10), row(20)], root: root, path: "project/b.jsonl")
        value = await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: root)
        XCTAssertEqual(value?.todayTokens, 120)
        XCTAssertEqual(value?.estimatedCost?.pricedRecords, 1)
        try write([], root: root, path: "project/b.jsonl")
        value = await ClaudeLocalTokenUsageService.fetch(now: now, rootURL: root)
        XCTAssertEqual(value?.todayTokens, 110)
    }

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
