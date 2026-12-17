import Foundation

enum CodexLocalCostService {
    private struct Contribution {
        let identity: String?
        let cost: Double?
    }
    private struct FileUsage {
        var records: [Contribution] = []
        var incomplete = false
    }
    private static let fileCache = LocalUsageFileCache<FileUsage>()
    static func fetch(now: Date = Date(), rootURL: URL? = nil) async -> TokenCostEstimate? {
        await Task.detached(priority: .utility) { scan(now: now, rootURL: rootURL) }.value
    }

    static func scan(now: Date, rootURL: URL?) -> TokenCostEstimate? {
        let root = rootURL ?? homeURL()
        let roots = ["sessions", "archived_sessions"].map { root.appendingPathComponent($0, isDirectory: true) }
        guard roots.contains(where: { FileManager.default.fileExists(atPath: $0.path) }) else { return nil }
        let start = Calendar.current.startOfDay(for: now)
        let fractional = ISO8601DateFormatter()
        fractional.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        let basic = ISO8601DateFormatter()
        let decoder = JSONDecoder()
        let keys: Set<URLResourceKey> = [.isRegularFileKey, .isSymbolicLinkKey, .contentModificationDateKey]
        var result = TokenCostEstimate(updatedAt: now)
        var seen = Set<String>()
        let markers = ["token_usage_record", "turn_context", "token_count"].map { Data($0.utf8) }
        for directory in roots {
            guard let files = FileManager.default.enumerator(at: directory, includingPropertiesForKeys: Array(keys), options: [.skipsHiddenFiles]) else { continue }
            for case let url as URL in files {
                guard url.pathExtension == "jsonl", let values = try? url.resourceValues(forKeys: keys),
                      values.isRegularFile == true, values.isSymbolicLink != true,
                      (values.contentModificationDate ?? .distantPast) >= start else { continue }
                if Task.isCancelled { result.incompleteScan = true; return result }
                let file = fileCache.read(url, day: start, now: now) {
                    var file = FileUsage()
                    var validUntil = Date.distantFuture
                    var models: [String: String] = [:]
                    var identities = Set<String>()
                    var nativeToday = false
                    var legacyToday = false
                    let complete = LocalUsageLogReader.forEachLine(in: url) { line in
                        guard markers.contains(where: { line.range(of: $0) != nil }),
                              let record = try? decoder.decode(CostRecord.self, from: line),
                              let payload = record.payload else { return }
                        let turn = payload.turnID ?? ""
                        if record.type == "turn_context" {
                            // Key by turn: interleaved subagent/parent records must not borrow a model.
                            if !turn.isEmpty { models[turn] = payload.model ?? payload.modelName }
                            return
                        }
                        guard let timestamp = record.timestamp,
                              let date = fractional.date(from: timestamp) ?? basic.date(from: timestamp),
                              date >= start else { return }
                        if date > now { validUntil = min(validUntil, date); return }
                        if record.type == "event_msg", payload.type == "token_count" {
                            legacyToday = true; return
                        }
                        guard record.type == "token_usage_record" else { return }
                        nativeToday = true
                        let identity = payload.responseID.flatMap { $0.isEmpty ? nil : $0 }
                        if let identity, !identities.insert(identity).inserted { return }
                        let model = payload.model ?? models[turn]
                        let counts = payload.usage?.counts
                        file.records.append(Contribution(identity: identity,
                            cost: identity == nil ? nil : TokenCostPricing.cost(model: model, counts: counts, at: date)))
                    }
                    file.incomplete = !complete || (legacyToday && !nativeToday)
                    return .init(value: file,
                                 estimatedBytes: file.records.reduce(128) { $0 + 96 + ($1.identity?.utf8.count ?? 0) },
                                 complete: complete, validUntil: validUntil)
                }
                for record in file.records {
                    if let identity = record.identity, !seen.insert(identity).inserted { continue }
                    result.include(record.cost)
                }
                if file.incomplete { result.incompleteScan = true }
            }
        }
        return result
    }

    // Decode only billing metadata. JSONSerialization also materializes large prompts,
    // tool output and instructions in matching context records that we never use.
    private struct CostRecord: Decodable {
        let type: String
        let timestamp: String?
        let payload: Payload?
        enum CodingKeys: String, CodingKey { case type, timestamp, payload }
        init(from decoder: Decoder) throws {
            let values = try decoder.container(keyedBy: CodingKeys.self)
            type = try values.decode(String.self, forKey: .type)
            timestamp = try? values.decode(String.self, forKey: .timestamp)
            payload = ["turn_context", "token_usage_record", "event_msg"].contains(type)
                ? try? values.decode(Payload.self, forKey: .payload) : nil
        }
    }

    private struct Payload: Decodable {
        let type: String?
        let turnID: String?
        let responseID: String?
        let model: String?
        let modelName: String?
        let usage: UsageFields?
        enum CodingKeys: String, CodingKey {
            case type, model, usage
            case turnID = "turn_id", responseID = "response_id", modelName = "model_name"
        }
        init(from decoder: Decoder) throws {
            let values = try decoder.container(keyedBy: CodingKeys.self)
            type = try? values.decode(String.self, forKey: .type)
            turnID = try? values.decode(String.self, forKey: .turnID)
            responseID = try? values.decode(String.self, forKey: .responseID)
            model = try? values.decode(String.self, forKey: .model)
            modelName = try? values.decode(String.self, forKey: .modelName)
            usage = try? values.decode(UsageFields.self, forKey: .usage)
        }
    }

    private struct UsageFields: Decodable {
        let counts: PricedTokenCounts?
        enum CodingKeys: String, CodingKey, CaseIterable {
            case input_tokens, output_tokens, cached_input_tokens, cache_write_input_tokens, reasoning_output_tokens
        }
        init(from decoder: Decoder) throws {
            let values = try decoder.container(keyedBy: CodingKeys.self)
            var fields: [String: Any] = [:]
            for key in CodingKeys.allCases where values.contains(key) {
                if let value = try? values.decode(Int64.self, forKey: key) {
                    fields[key.rawValue] = value
                } else if let value = try? values.decode(String.self, forKey: key) {
                    fields[key.rawValue] = value
                } else {
                    counts = nil
                    return
                }
            }
            counts = PricedTokenCounts.codex(fields)
        }
    }

    static func homeURL(environment: [String: String] = ProcessInfo.processInfo.environment,
                        home: URL = FileManager.default.homeDirectoryForCurrentUser) -> URL {
        environment["CODEX_HOME"].flatMap { $0.isEmpty ? nil : URL(fileURLWithPath: $0, isDirectory: true) }
            ?? home.appendingPathComponent(".codex", isDirectory: true)
    }
}
