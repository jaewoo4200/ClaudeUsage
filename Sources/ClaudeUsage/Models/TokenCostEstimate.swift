import Foundation

struct TokenCostEstimate: Equatable {
    var usd: Double = 0
    var pricedRecords: Int = 0
    var unpricedRecords: Int = 0
    var incompleteScan = false
    let updatedAt: Date

    var availableUSD: Double? { pricedRecords > 0 ? usd : nil }

    func current(on date: Date, calendar: Calendar = .current) -> TokenCostEstimate? {
        calendar.isDate(updatedAt, inSameDayAs: date) ? self : nil
    }

    mutating func include(_ cost: Double?) {
        guard let cost, cost.isFinite, cost >= 0 else { unpricedRecords += 1; return }
        usd += cost
        pricedRecords += 1
    }

    static func display(_ value: Double?) -> String {
        guard let value else { return "—" }
        if value > 0 && value < 0.01 { return "< $0.01" }
        return "≈ " + value.formatted(.currency(code: "USD").locale(Locale(identifier: "en_US")))
    }
}

struct PricedTokenCounts: Equatable {
    let input: Int64
    let output: Int64
    let cacheRead: Int64
    let cacheWriteShort: Int64
    let cacheWriteLong: Int64

    var prompt: Double { Double(input) + Double(cacheRead) + Double(cacheWriteShort) + Double(cacheWriteLong) }

    static func claude(_ usage: [String: Any]) -> PricedTokenCounts? {
        guard let input = LocalUsageLogReader.number(usage["input_tokens"]),
              let output = LocalUsageLogReader.number(usage["output_tokens"]),
              let read = count(usage, "cache_read_input_tokens"),
              let write = count(usage, "cache_creation_input_tokens") else { return nil }
        let creation = usage["cache_creation"] as? [String: Any] ?? [:]
        guard let short = count(creation, "ephemeral_5m_input_tokens"),
              let long = count(creation, "ephemeral_1h_input_tokens"),
              short <= write, long == write - short else { return nil }
        // An aggregate cache-write count without its lifetime cannot be priced safely.
        return .init(input: input, output: output, cacheRead: read, cacheWriteShort: short, cacheWriteLong: long)
    }

    static func codex(_ usage: [String: Any]) -> PricedTokenCounts? {
        guard let input = LocalUsageLogReader.number(usage["input_tokens"]),
              let output = LocalUsageLogReader.number(usage["output_tokens"]),
              let read = count(usage, "cached_input_tokens"), read <= input,
              let write = count(usage, "cache_write_input_tokens"), write <= input - read,
              let reasoning = count(usage, "reasoning_output_tokens"), reasoning <= output else { return nil }
        // Current Codex records do not distinguish 30m/12h writes. Exclude those requests.
        guard write == 0 else { return nil }
        return .init(input: input - read, output: output, cacheRead: read, cacheWriteShort: 0, cacheWriteLong: 0)
    }

    private static func count(_ usage: [String: Any], _ key: String) -> Int64? {
        usage[key] == nil ? 0 : LocalUsageLogReader.number(usage[key])
    }
}

enum TokenCostPricing {
    static let checkedAt = "2026-11-24"
    static let openAIURL = URL(string: "https://developers.openai.com/api/docs/pricing")!
    static let anthropicURL = URL(string: "https://platform.claude.com/docs/en/about-claude/pricing")!

    private struct Rate {
        let input: Double
        let output: Double
        let read: Double
        let longContext: Bool
        init(_ input: Double, _ output: Double, _ read: Double, longContext: Bool = false) {
            self.input = input; self.output = output; self.read = read; self.longContext = longContext
        }
    }

    // USD per million tokens, Standard API rates. No subscription/speed-tier billing inference.
    private static let rates: [String: Rate] = [
        "gpt-6.2-astra": .init(8, 40, 0.4, longContext: true),
        "gpt-6.2-sol": .init(2, 10, 0.1, longContext: true),
        "gpt-6-astra": .init(10, 50, 1, longContext: true),
        "gpt-6.1-sol": .init(2, 10, 0.1, longContext: true),
        "gpt-5.6-sol": .init(4, 20, 0.4, longContext: true),
        "gpt-5.3-codex": .init(1.75, 14, 0.175),
        "claude-fable-5-2": .init(8, 40, 0.2),
        "claude-mythos-5-2": .init(8, 40, 0.2),
        "claude-opus-5-5": .init(4, 20, 0.2),
        "claude-sonnet-5-5": .init(2, 10, 0.1),
        "claude-fable-5-1": .init(10, 50, 0.25),
        "claude-mythos-5-1": .init(10, 50, 0.25),
        "claude-fable-5": .init(10, 50, 1),
        "claude-mythos-5": .init(10, 50, 1),
        "claude-opus-5": .init(5, 25, 0.5),
        "claude-opus-4-8": .init(5, 25, 0.5),
        "claude-opus-4-7": .init(5, 25, 0.5),
        "claude-opus-4-6": .init(5, 25, 0.5),
        "claude-sonnet-5": .init(2, 10, 0.2),
        "claude-sonnet-4-6": .init(3, 15, 0.3)
    ]

    static func cost(model: String?, counts: PricedTokenCounts?, at date: Date) -> Double? {
        guard let model, let counts,
              [counts.input, counts.output, counts.cacheRead, counts.cacheWriteShort, counts.cacheWriteLong].allSatisfy({ $0 >= 0 }) else { return nil }
        let canonical = model.replacingOccurrences(of: #"-\d{4}-?\d{2}-?\d{2}$"#, with: "", options: .regularExpression)
        let key = canonical == "gpt-5.6" ? "gpt-5.6-sol" : canonical
        // The published GPT-5.6 Sol promotion ends November 30. Do not guess its next price.
        if key == "gpt-5.6-sol", date >= Date(timeIntervalSince1970: 1_796_083_200) { return nil }
        guard let rate = rates[key] else { return nil }
        let long = rate.longContext && counts.prompt > 272_000
        let inputMultiplier = long ? 2.0 : 1.0
        let outputMultiplier = long ? 1.5 : 1.0
        let writeLongMultiplier = key.hasPrefix("claude-") ? 2.0 : 2.5
        let inputCost = Double(counts.input) * rate.input + Double(counts.cacheRead) * rate.read
            + Double(counts.cacheWriteShort) * rate.input * 1.25
            + Double(counts.cacheWriteLong) * rate.input * writeLongMultiplier
        return (inputCost * inputMultiplier + Double(counts.output) * rate.output * outputMultiplier) / 1_000_000
    }
}
