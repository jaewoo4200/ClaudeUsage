import Foundation

/// Gemini Apps subscription limits, not Gemini CLI or Google Cloud API quotas.
struct GeminiUsageData: Equatable {
    struct Window: Equatable {
        let utilization: Double
        let resetsAt: Date?
    }

    let fiveHour: Window?
    let weekly: Window?
    let subscriptionTier: String?

    var primaryUtilization: Double? { fiveHour?.utilization ?? weekly?.utilization }
    // Only map tiers verified in the web response. Do not guess a plan from CLI credentials.
    var planDisplayName: String { subscriptionTier == "TIER1" ? "Pro" : "Gemini app" }

    static func decode(_ data: Data) throws -> GeminiUsageData {
        guard var text = String(data: data, encoding: .utf8) else { throw GeminiUsageError.responseChanged }
        text = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if text.hasPrefix(")]}'") { text = String(text.dropFirst(4)).trimmingCharacters(in: .whitespacesAndNewlines) }
        // HTML may be a challenge or temporary error, not necessarily a signed-out account.
        guard !text.hasPrefix("<") else { throw GeminiUsageError.requestRejected }
        guard let json = text.data(using: .utf8),
              let results = try? JSONDecoder().decode([ResultEnvelope].self, from: json) else {
            throw GeminiUsageError.responseChanged
        }
        guard let result = results.first(where: { $0.data?.hasViewer == true }), let envelope = result.data else {
            throw results.contains(where: \.hasUsageAuthenticationError) ? GeminiUsageError.authExpired : .responseChanged
        }
        guard let viewer = envelope.viewer else { throw GeminiUsageError.authExpired }
        guard let usage = viewer.rpcs?.getUsageInfo, let pools = usage.pools else {
            // Gemini can return HTTP 200 with a viewer but an unauthenticated usage RPC.
            throw result.hasUsageAuthenticationError ? GeminiUsageError.authExpired : .responseChanged
        }
        let fiveHour = pools.first { $0.poolType == "GXU_FIVE_HOURLY" }?.window
        let weekly = pools.first { $0.poolType == "GXU_WEEKLY" }?.window
        guard fiveHour != nil || weekly != nil else { throw GeminiUsageError.noLimits }
        return GeminiUsageData(fiveHour: fiveHour, weekly: weekly, subscriptionTier: usage.subscriptionTier)
    }

    private struct ResultEnvelope: Decodable {
        let data: ViewerEnvelope?
        let errors: [GraphQLError]
        var hasUsageAuthenticationError: Bool {
            if errors.contains(where: \.isUsageAuthenticationError) { return true }
            // Expired web sessions can deny the usage RPC (7) while a sibling
            // viewer RPC reports invalid credentials (16) in the same envelope.
            // A permission error alone is not evidence of expired credentials.
            return errors.contains { $0.code == 7 && $0.path?.isEmpty == false && $0.coversUsagePath }
                && errors.contains { $0.code == 16 && $0.isViewerRPC }
        }

        enum CodingKeys: String, CodingKey { case data, errors }
        init(from decoder: Decoder) throws {
            let container = try decoder.container(keyedBy: CodingKeys.self)
            data = try container.decodeIfPresent(ViewerEnvelope.self, forKey: .data)
            // Auxiliary errors must not invalidate otherwise usable quota data.
            errors = (try? container.decode([GraphQLError].self, forKey: .errors)) ?? []
        }
    }
    private struct GraphQLError: Decodable {
        let path: [String]?
        let extensions: Extensions?
        struct Extensions: Decodable { let status: Status? }
        struct Status: Decodable { let code: Int? }

        enum CodingKeys: String, CodingKey { case path, extensions }
        init(from decoder: Decoder) throws {
            let container = try? decoder.container(keyedBy: CodingKeys.self)
            extensions = try? container?.decode(Extensions.self, forKey: .extensions)
            if container?.contains(.path) == true, (try? container?.decodeNil(forKey: .path)) != true {
                // An invalid path is not a global error; it must not discard other errors either.
                path = (try? container?.decode([String].self, forKey: .path)) ?? [""]
            } else { path = nil }
        }

        var code: Int? { extensions?.status?.code }

        var isUsageAuthenticationError: Bool { code == 16 && coversUsagePath }

        var coversUsagePath: Bool {
            guard let path, !path.isEmpty else { return true }
            let usagePath = ["viewer", "rpcs", "getUsageInfo"]
            return path.starts(with: usagePath) || usagePath.starts(with: path)
        }

        var isViewerRPC: Bool {
            guard let path, path.first == "viewer", path.allSatisfy({ !$0.isEmpty }) else { return false }
            return (path.count >= 3 && path[1] == "rpcs")
                || (path.count >= 4 && path[2] == "rpcs")
        }
    }
    private struct ViewerEnvelope: Decodable {
        let viewer: Viewer?
        let hasViewer: Bool
        enum CodingKeys: String, CodingKey { case viewer }
        init(from decoder: Decoder) throws {
            let container = try decoder.container(keyedBy: CodingKeys.self)
            hasViewer = container.contains(.viewer)
            viewer = try container.decodeIfPresent(Viewer.self, forKey: .viewer)
        }
    }
    private struct Viewer: Decodable { let rpcs: RPCs? }
    private struct RPCs: Decodable { let getUsageInfo: Usage? }
    private struct Usage: Decodable { let pools: [Pool]?; let subscriptionTier: String? }
    private struct Pool: Decodable {
        let poolType: String?
        let percentageUsed: Double?
        let gxu: Reset?
        struct Reset: Decodable { let windowRefreshesAt: String? }

        var window: Window? {
            guard let fraction = percentageUsed, fraction.isFinite, fraction >= 0 else { return nil }
            let formatter = ISO8601DateFormatter()
            let reset = gxu?.windowRefreshesAt.flatMap { value -> Date? in
                formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
                if let date = formatter.date(from: value) { return date }
                formatter.formatOptions = [.withInternetDateTime]
                return formatter.date(from: value)
            }
            return Window(utilization: min(100, fraction * 100), resetsAt: reset)
        }
    }
}
