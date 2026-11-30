import AppKit
import SweetCookieKit

enum BrowserSessionProvider: Sendable {
    case claude, gemini

    var domains: [String] { self == .claude ? ["claude.ai"] : ["google.com", "gemini.google.com"] }
    var requestURL: URL {
        URL(string: self == .claude ? "https://claude.ai/api/organizations"
            : "https://gemini.google.com/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery")!
    }
    var allowedNames: Set<String> {
        self == .claude ? ["sessionKey", "lastActiveOrg"] : GeminiWebSession.allowedCookieNames
    }

    func loginURL(accountIndex: Int) -> URL {
        if self == .claude { return BrowserSession.loginURL }
        var url = URLComponents(url: GeminiUsageService.usageURL, resolvingAgainstBaseURL: false)!
        url.queryItems = [URLQueryItem(name: "authuser", value: String(accountIndex))]
        return url.url!
    }
}

enum BrowserConnectionError: Error, Equatable {
    case consentRequired, noSession, accessDenied, unreadable, ambiguous, browserUnavailable

    @MainActor var message: String {
        switch self {
        case .consentRequired: return "browser_consent_required".l
        case .noSession: return "browser_no_session".l
        case .accessDenied: return "browser_access_denied".l
        case .unreadable: return "browser_read_failed".l
        case .ambiguous: return "browser_ambiguous".l
        case .browserUnavailable: return "browser_unavailable".l
        }
    }
}

/// Reads one explicitly selected store. Background recovery requires a separate persisted opt-in.
struct BrowserSessionImporter: Sendable {
    static let supportedBrowsers: [Browser] = [.chrome, .edge, .brave, .safari]
    var discover: @Sendable (Browser) -> [BrowserCookieStore] = { browser in
        BrowserCookieClient(configuration: .init(homeDirectories: [FileManager.default.homeDirectoryForCurrentUser]))
            .stores(for: browser)
    }
    var read: @Sendable (BrowserCookieQuery, BrowserCookieStore) throws -> [BrowserCookieRecord] = { query, store in
        try BrowserCookieClient().records(matching: query, in: store)
    }

    func cookie(provider: BrowserSessionProvider, store: BrowserCookieStore, consent: Bool,
                allowInteraction: Bool = true) async throws -> String {
        guard consent else { throw BrowserConnectionError.consentRequired }
        guard Self.supportedBrowsers.contains(store.browser) else { throw BrowserConnectionError.browserUnavailable }
        // Safari's synthetic default store otherwise searches other stores internally.
        guard store.databaseURL != nil else { throw BrowserConnectionError.accessDenied }
        try Task.checkCancellation()
        let worker = Task.detached(priority: allowInteraction ? .userInitiated : .utility) {
            try Task.checkCancellation()
            do {
                let query = BrowserCookieQuery(domains: provider.domains, domainMatch: .exact)
                // Task.detached does not inherit TaskLocal values; apply the gate inside the worker.
                let records = try allowInteraction ? read(query, store)
                    : BrowserCookieKeychainAccessGate.withUserInteractionDisallowed { try read(query, store) }
                try Task.checkCancellation()
                return try Self.header(records: records, provider: provider)
            } catch is CancellationError { throw CancellationError() }
            catch let error as BrowserConnectionError { throw error }
            catch let error as BrowserCookieError {
                switch error {
                case .accessDenied: throw BrowserConnectionError.accessDenied
                case .notFound: throw BrowserConnectionError.noSession
                case .loadFailed: throw BrowserConnectionError.unreadable
                }
            } catch { throw BrowserConnectionError.unreadable }
        }
        return try await withTaskCancellationHandler {
            let value = try await worker.value
            try Task.checkCancellation()
            return value
        } onCancel: { worker.cancel() }
    }

    static func header(records: [BrowserCookieRecord], provider: BrowserSessionProvider, now: Date = Date()) throws -> String {
        let url = provider.requestURL
        let host = url.host!
        var values: [String: String] = [:]
        for record in records {
            let domain = record.domain.lowercased().trimmingCharacters(in: CharacterSet(charactersIn: "."))
            guard provider.domains.contains(domain), provider.allowedNames.contains(record.name),
                  domain == host || (record.scope == .domain && host.hasSuffix("." + domain)),
                  record.expires.map({ $0 > now }) ?? true,
                  !record.isSecure || url.scheme == "https",
                  record.path.hasPrefix("/"),
                  url.path == record.path || url.path.hasPrefix(record.path.hasSuffix("/") ? record.path : record.path + "/"),
                  !record.value.isEmpty, record.value.utf8.count <= 16_384,
                  record.value.utf8.allSatisfy({ $0 > 32 && $0 < 127 && $0 != 59 && $0 != 44 && $0 != 34 && $0 != 92 })
            else { continue }
            if let old = values[record.name], old != record.value { throw BrowserConnectionError.ambiguous }
            values[record.name] = record.value
        }
        if provider == .claude {
            guard let session = values["sessionKey"], BrowserSession.cookie(from: session) != nil else {
                throw BrowserConnectionError.noSession
            }
        }
        let header = values.keys.sorted().map { "\($0)=\(values[$0]!)" }.joined(separator: "; ")
        if provider == .gemini {
            guard let session = try? GeminiWebSession(cookie: header, accountIndex: 0) else {
                throw BrowserConnectionError.noSession
            }
            return session.cookie
        }
        return header
    }

    @MainActor static func openLogin(browser: Browser, store: BrowserCookieStore?, provider: BrowserSessionProvider,
                                     accountIndex: Int) async throws {
        let bundleID: String
        switch browser {
        case .chrome: bundleID = "com.google.Chrome"
        case .edge: bundleID = "com.microsoft.edgemac"
        case .brave: bundleID = "com.brave.Browser"
        case .safari: bundleID = "com.apple.Safari"
        default: throw BrowserConnectionError.browserUnavailable
        }
        guard let app = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else {
            throw BrowserConnectionError.browserUnavailable
        }
        let url = provider.loginURL(accountIndex: accountIndex)
        let config = NSWorkspace.OpenConfiguration()
        if browser.usesChromiumProfileStore, let store, store.browser == browser {
            // A normal browser launch, with only the selected profile. No automation/debug/security flags.
            config.createsNewApplicationInstance = true
            config.arguments = ["--profile-directory=\(URL(fileURLWithPath: store.profile.id).lastPathComponent)", url.absoluteString]
            _ = try await NSWorkspace.shared.openApplication(at: app, configuration: config)
        } else {
            _ = try await NSWorkspace.shared.open([url], withApplicationAt: app, configuration: config)
        }
    }
}
