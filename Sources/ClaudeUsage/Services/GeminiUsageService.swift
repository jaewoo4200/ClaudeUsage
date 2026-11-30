import Foundation

enum GeminiUsageError: String, Error, Codable {
    case invalidCookie, authExpired, requestRejected, responseChanged, noLimits, rateLimited, network, keychain
    case automaticReconnectNeedsAction, keychainRead, storedSessionMissing

    @MainActor var message: String {
        switch self {
        case .invalidCookie: return "gemini_invalid_cookie".l
        case .authExpired: return "gemini_session_expired".l
        case .requestRejected: return "gemini_request_rejected".l
        case .responseChanged: return "gemini_response_changed".l
        case .noLimits: return "gemini_no_limits".l
        case .rateLimited: return "gemini_rate_limited".l
        case .network: return "gemini_network_error".l
        case .keychain: return "login_keychain_error".l
        case .keychainRead: return "gemini_keychain_read_error".l
        case .storedSessionMissing: return "gemini_stored_session_missing".l
        case .automaticReconnectNeedsAction: return "gemini_reconnect_needs_action".l
        }
    }
}

struct GeminiWebSession: Codable, Equatable {
    let cookie: String
    let accountIndex: Int
    let recoveryID: UUID?
    let recoveryScope: String?
    static let allowedCookieNames: Set<String> = ["SID", "HSID", "SSID", "APISID", "SAPISID", "SIDCC",
        "__Secure-1PSID", "__Secure-3PSID", "__Secure-1PAPISID", "__Secure-3PAPISID",
        "__Secure-1PSIDTS", "__Secure-3PSIDTS", "__Secure-1PSIDCC", "__Secure-3PSIDCC"]

    init(cookie: String, accountIndex: Int, recoveryID: UUID? = nil, recoveryScope: String? = nil) throws {
        guard (0...9).contains(accountIndex), cookie.utf8.count <= 32_768,
              !cookie.unicodeScalars.contains(where: { $0.value < 32 || $0.value == 127 }) else {
            throw GeminiUsageError.invalidCookie
        }
        var input = cookie.trimmingCharacters(in: .whitespaces)
        if input.lowercased().hasPrefix("cookie:") { input = String(input.dropFirst(7)) }
        var seen = Set<String>()
        var fields: [String] = []
        for part in input.split(separator: ";") {
            let pair = part.trimmingCharacters(in: .whitespaces).split(separator: "=", maxSplits: 1)
            guard pair.count == 2 else { continue }
            let name = String(pair[0])
            guard Self.allowedCookieNames.contains(name), seen.insert(name).inserted else { continue }
            fields.append("\(name)=\(pair[1])")
        }
        guard !seen.isDisjoint(with: ["SID", "__Secure-1PSID", "__Secure-3PSID"]) else {
            throw GeminiUsageError.invalidCookie
        }
        self.cookie = fields.joined(separator: "; ")
        self.accountIndex = accountIndex
        self.recoveryID = recoveryID
        self.recoveryScope = recoveryScope
    }

    func refreshed(from response: HTTPURLResponse, now: Date = Date()) throws -> GeminiWebSession {
        guard response.statusCode == 200, let url = response.url,
              url.scheme == "https", url.host == "gemini.google.com" else { return self }
        let fields = response.allHeaderFields.reduce(into: [String: String]()) { result, field in
            if let key = field.key as? String, let value = field.value as? String { result[key] = value }
        }
        var pairs = cookie.split(separator: ";").compactMap { part -> (String, String)? in
            let pair = part.trimmingCharacters(in: .whitespaces).split(separator: "=", maxSplits: 1)
            return pair.count == 2 ? (String(pair[0]), String(pair[1])) : nil
        }
        for update in HTTPCookie.cookies(withResponseHeaderFields: fields, for: url) {
            let domain = update.domain.lowercased().trimmingCharacters(in: CharacterSet(charactersIn: "."))
            let path = update.path
            let matchesPath = url.path == path || (url.path.hasPrefix(path) &&
                (path.hasSuffix("/") || url.path.dropFirst(path.count).hasPrefix("/")))
            guard Self.allowedCookieNames.contains(update.name), update.isSecure,
                  ["google.com", "gemini.google.com"].contains(domain), matchesPath else { continue }
            let deleted = update.value.isEmpty || (update.expiresDate.map { $0 <= now } ?? false)
                || (update.properties?[.maximumAge].map { String(describing: $0) } == "0")
            if let index = pairs.firstIndex(where: { $0.0 == update.name }) {
                if deleted { pairs.remove(at: index) } else { pairs[index].1 = update.value }
            } else if !deleted {
                pairs.append((update.name, update.value))
            }
        }
        // Keep stable ordering so unchanged responses do not cause Keychain writes.
        return try GeminiWebSession(cookie: pairs.map { "\($0.0)=\($0.1)" }.joined(separator: "; "),
                                    accountIndex: accountIndex, recoveryID: recoveryID, recoveryScope: recoveryScope)
    }
}

struct GeminiUsageFetch: Equatable {
    let usage: GeminiUsageData
    let session: GeminiWebSession
}

enum GeminiSessionStore {
    private static let account = "gemini.web-session"
    static func load() throws -> GeminiWebSession? {
        do {
            guard let text = try CookieStore.loadChecked(account: account, allowInteraction: false) else { return nil }
            let stored = try JSONDecoder().decode(GeminiWebSession.self, from: Data(text.utf8))
            return try GeminiWebSession(cookie: stored.cookie, accountIndex: stored.accountIndex,
                                        recoveryID: stored.recoveryID, recoveryScope: stored.recoveryScope)
        } catch { throw GeminiUsageError.keychainRead }
    }
    static func save(_ session: GeminiWebSession, allowInteraction: Bool = true) -> Bool {
        guard let data = try? JSONEncoder().encode(session), let text = String(data: data, encoding: .utf8) else { return false }
        return CookieStore.save(text, account: account, allowInteraction: allowInteraction)
    }
    static func clear() -> Bool { CookieStore.clear(account: account) }
}

enum GeminiUsageService {
    static let usageURL = URL(string: "https://gemini.google.com/usage")!

    // UsagePageQuery from Gemini's public UsagePageSurface bundle, also documented by CodexBar.
    static func request(session: GeminiWebSession) throws -> URLRequest {
        var url = URLComponents(string: "https://gemini.google.com/_/BardChatUi/graphql/schemas/GEMINI_WEB_GRAPHQL/executeQuery")!
        let variables: [String: Any] = [
            "g1Request": ["entrypoints": ["GEMINI_USAGE_SETTINGS_UPGRADE_BANNER"]],
            "workspaceRequest": ["recommendationsForSurfaceRequests": [String]()]
        ]
        let data = try JSONSerialization.data(withJSONObject: variables, options: [.sortedKeys])
        url.queryItems = [
            URLQueryItem(name: "query_signature", value: "2/dWbCvkVB0X16r9NPnxifeOAAqdCqMf0xeWvau9yPy7g="),
            URLQueryItem(name: "variables", value: String(decoding: data, as: UTF8.self))
        ]
        // Gemini redirects the default-account query when authuser=0 is supplied.
        // Match its usage page request; keep explicit routing for non-default accounts.
        if session.accountIndex > 0 {
            url.queryItems?.append(URLQueryItem(name: "authuser", value: String(session.accountIndex)))
        }
        var request = URLRequest(url: url.url!, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.setValue(usageURL.absoluteString, forHTTPHeaderField: "Referer")
        request.setValue(session.cookie, forHTTPHeaderField: "Cookie")
        if session.accountIndex > 0 {
            request.setValue(String(session.accountIndex), forHTTPHeaderField: "X-Goog-AuthUser")
        }
        return request
    }

    static func fetch(session: GeminiWebSession, transport: URLSession? = nil) async throws -> GeminiUsageData {
        try await fetchSnapshot(session: session, transport: transport).usage
    }

    static func fetchSnapshot(session: GeminiWebSession, transport: URLSession? = nil) async throws -> GeminiUsageFetch {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.httpCookieStorage = nil
        configuration.httpShouldSetCookies = false
        configuration.urlCache = nil
        let client = transport ?? URLSession(configuration: configuration, delegate: NoRedirects(), delegateQueue: nil)
        defer { if transport == nil { client.invalidateAndCancel() } }
        do {
            let (data, response) = try await client.data(for: request(session: session))
            try Task.checkCancellation()
            guard let http = response as? HTTPURLResponse else { throw GeminiUsageError.network }
            switch http.statusCode {
            case 200: break
            case 401: throw GeminiUsageError.authExpired
            case 301...399, 403: throw GeminiUsageError.requestRejected
            case 429: throw GeminiUsageError.rateLimited
            default: throw GeminiUsageError.network
            }
            guard data.count <= 1_048_576 else { throw GeminiUsageError.responseChanged }
            let usage = try GeminiUsageData.decode(data)
            // Accept renewal only after a valid usage response, never from redirects or error pages.
            let refreshed = try session.refreshed(from: http)
            return GeminiUsageFetch(usage: usage, session: refreshed)
        } catch is CancellationError {
            throw CancellationError()
        } catch let error as GeminiUsageError {
            throw error
        } catch {
            // Never include response bodies, cookies, or account details in error messages.
            throw GeminiUsageError.network
        }
    }

    private final class NoRedirects: NSObject, URLSessionTaskDelegate {
        func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                        newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
            completionHandler(nil)
        }
    }
}
