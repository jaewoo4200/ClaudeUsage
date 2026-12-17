import Foundation

struct ClaudeLocalTokenUsage: Equatable {
    let todayTokens: Int64
    let updatedAt: Date
    var estimatedCost: TokenCostEstimate? = nil

    func tokens(on date: Date, calendar: Calendar = .current) -> Int64? {
        guard calendar.isDate(updatedAt, inSameDayAs: date), todayTokens >= 0 else { return nil }
        return todayTokens
    }
}

enum ClaudeLocalTokenUsageService {
    private struct Contribution {
        let tokens: Int64
        let cost: Double?
    }
    private struct FileUsage {
        var records: [String: Contribution] = [:]
        var incomplete = false
    }
    private static let fileCache = LocalUsageFileCache<FileUsage>()
    static func fetch(now: Date = Date(), rootURL: URL? = nil) async -> ClaudeLocalTokenUsage? {
        await Task.detached(priority: .utility) {
            scan(now: now, rootURL: rootURL)
        }.value
    }

    private static func scan(now: Date, rootURL: URL?) -> ClaudeLocalTokenUsage? {
        let root = rootURL ?? projectsURL()
        guard FileManager.default.fileExists(atPath: root.path) else { return nil }

        let calendar = Calendar.current
        let todayStart = calendar.startOfDay(for: now)
        let keys: Set<URLResourceKey> = [.isRegularFileKey, .isSymbolicLinkKey, .contentModificationDateKey]
        guard let enumerator = FileManager.default.enumerator(
            at: root,
            includingPropertiesForKeys: Array(keys),
            options: [.skipsHiddenFiles]
        ) else { return nil }

        var todayTokens: Int64 = 0
        var seenMessages: [String: Int64] = [:]
        var costs: [String: (tokens: Int64, value: Double?)] = [:]
        var estimate = TokenCostEstimate(updatedAt: now)

        for case let url as URL in enumerator {
            guard url.pathExtension == "jsonl",
                  let values = try? url.resourceValues(forKeys: keys),
                  values.isRegularFile == true,
                  values.isSymbolicLink != true,
                  (values.contentModificationDate ?? .distantPast) >= todayStart else {
                continue
            }

            if Task.isCancelled { estimate.incompleteScan = true; break }
            let file = fileCache.read(url, day: todayStart, now: now) {
                var file = FileUsage()
                var validUntil = Date.distantFuture
                let complete = LocalUsageLogReader.forEachLine(in: url) { line in
                    guard let object = try? JSONSerialization.jsonObject(with: line) as? [String: Any],
                          let message = object["message"] as? [String: Any],
                          let usage = message["usage"] as? [String: Any],
                          let timestamp = object["timestamp"] as? String,
                          let date = parseDate(timestamp),
                          date >= todayStart else { return }
                    if date > now { validUntil = min(validUntil, date); return }

                    let requestID = object["requestId"] as? String ?? ""
                    let messageID = message["id"] as? String
                    let identity = "\(requestID)|\(messageID?.isEmpty == false ? messageID! : timestamp)"

                    let tokens = [
                        "input_tokens",
                        "output_tokens",
                        "cache_creation_input_tokens",
                        "cache_read_input_tokens"
                    ]
                    .compactMap { number(usage[$0]) }
                    .reduce(Int64(0), saturatingAdd)

                    // Streaming snapshots repeat a message with growing usage, sometimes at new timestamps.
                    if file.records[identity] == nil || tokens >= file.records[identity]!.tokens {
                        file.records[identity] = Contribution(tokens: tokens,
                            cost: TokenCostPricing.cost(model: message["model"] as? String,
                                                       counts: PricedTokenCounts.claude(usage), at: date))
                    }
                }
                file.incomplete = !complete
                return .init(value: file, estimatedBytes: file.records.keys.reduce(128) { $0 + 128 + $1.utf8.count },
                             complete: complete, validUntil: validUntil)
            }
            for (identity, record) in file.records {
                let previous = seenMessages[identity] ?? 0
                seenMessages[identity] = max(previous, record.tokens)
                todayTokens = saturatingAdd(todayTokens, max(0, record.tokens - previous))
                if costs[identity] == nil || record.tokens >= costs[identity]!.tokens {
                    costs[identity] = (record.tokens, record.cost)
                }
            }
            if file.incomplete { estimate.incompleteScan = true }
        }
        for cost in costs.values { estimate.include(cost.value) }

        return ClaudeLocalTokenUsage(
            todayTokens: todayTokens,
            updatedAt: now,
            estimatedCost: estimate
        )
    }

    static func projectsURL(environment: [String: String] = ProcessInfo.processInfo.environment,
                            home: URL = FileManager.default.homeDirectoryForCurrentUser) -> URL {
        let configured = environment["CLAUDE_CONFIG_DIR"].flatMap { $0.isEmpty ? nil : URL(fileURLWithPath: $0, isDirectory: true) }
        return (configured ?? home.appendingPathComponent(".claude", isDirectory: true))
            .appendingPathComponent("projects", isDirectory: true)
    }

    private static func parseDate(_ value: String) -> Date? {
        if let date = ISO8601DateFormatter.fractional.date(from: value) { return date }
        return ISO8601DateFormatter.basic.date(from: value)
    }

    private static func number(_ value: Any?) -> Int64? {
        let parsed: Int64?
        if let number = value as? NSNumber {
            guard CFGetTypeID(number) != CFBooleanGetTypeID() else { return nil }
            parsed = Int64(number.stringValue)
        } else if let string = value as? String { parsed = Int64(string) }
        else { parsed = nil }
        return parsed.flatMap { $0 >= 0 ? $0 : nil }
    }

    private static func saturatingAdd(_ left: Int64, _ right: Int64) -> Int64 {
        left > Int64.max - right ? Int64.max : left + right
    }
}

private extension ISO8601DateFormatter {
    static let fractional: ISO8601DateFormatter = {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        return formatter
    }()

    static let basic: ISO8601DateFormatter = {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime]
        return formatter
    }()
}
