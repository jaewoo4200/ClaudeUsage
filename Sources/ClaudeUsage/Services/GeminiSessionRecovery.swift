import Foundation
import CryptoKit
import SweetCookieKit

/// Consent is scoped to the exact store and account slot selected at connection time, not every browser.
struct GeminiRecoverySource: Codable, Equatable, Sendable {
    let id: UUID
    let consentVersion: Int
    let approvedAt: Date
    let browserID: String
    let profileID: String
    let storeKind: String
    let databasePath: String
    let label: String
    let accountIndex: Int
    var lastAttemptAt: Date?

    init(store: BrowserCookieStore, accountIndex: Int, consent: Bool, now: Date = Date()) throws {
        guard consent else { throw BrowserConnectionError.consentRequired }
        guard BrowserSessionImporter.supportedBrowsers.contains(store.browser),
              let url = store.databaseURL, url.isFileURL, (0...9).contains(accountIndex) else {
            throw BrowserConnectionError.browserUnavailable
        }
        id = UUID()
        consentVersion = 1
        approvedAt = now
        browserID = store.browser.rawValue
        profileID = store.profile.id
        storeKind = store.kind.rawValue
        databasePath = url.standardizedFileURL.path
        label = store.label
        self.accountIndex = accountIndex
    }

    var store: BrowserCookieStore? {
        guard consentVersion == 1, let browser = Browser(rawValue: browserID),
              BrowserSessionImporter.supportedBrowsers.contains(browser),
              let kind = BrowserCookieStoreKind(rawValue: storeKind),
              databasePath.hasPrefix("/"), !profileID.isEmpty, (0...9).contains(accountIndex),
              (browser == .safari ? kind == .safari : kind == .primary || kind == .network) else { return nil }
        return BrowserCookieStore(browser: browser, profile: .init(id: profileID, name: label), kind: kind,
                                  label: label, databaseURL: URL(fileURLWithPath: databasePath))
    }

    var scopeFingerprint: String {
        // Bind the persisted selection to Keychain too; editing preferences must not widen consent.
        let fields = [id.uuidString, String(consentVersion), browserID, profileID, storeKind, databasePath, String(accountIndex)]
        guard let data = try? JSONEncoder().encode(fields) else { return "" }
        return SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
    }

    func matches(store: BrowserCookieStore?, accountIndex: Int) -> Bool {
        guard let store, let approved = self.store else { return false }
        return self.accountIndex == accountIndex && approved.browser == store.browser
            && approved.profile.id == store.profile.id && approved.kind == store.kind
            && approved.databaseURL?.standardizedFileURL == store.databaseURL?.standardizedFileURL
    }
}

/// Only a timestamp and an allowlisted result are persisted, never credentials or server error text.
struct GeminiRecoveryAttempt: Codable, Equatable {
    enum Outcome: String, Codable {
        case started, succeeded, accessDenied, noSession, readFailed, timedOut, readerBusy
        case authRejected, requestRejected, responseChanged, noLimits, network, rateLimited, keychain, cancelled
    }
    let startedAt: Date
    var outcome: Outcome

    @MainActor var summary: String {
        String(format: "gemini_recovery_attempt".l,
               startedAt.formatted(.dateTime.month().day().hour().minute()
                .locale(Locale(identifier: LanguageStore.shared.current.rawValue))),
               "gemini_recovery_\(outcome.rawValue)".l)
    }
}

struct GeminiRecoveryDiagnostics {
    let defaults: UserDefaults
    private let key = "gemini.recoveryAttempt.v1"

    func load() -> GeminiRecoveryAttempt? {
        guard let data = defaults.data(forKey: key) else { return nil }
        return try? JSONDecoder().decode(GeminiRecoveryAttempt.self, from: data)
    }

    func save(_ attempt: GeminiRecoveryAttempt?) {
        if let attempt, let data = try? JSONEncoder().encode(attempt) { defaults.set(data, forKey: key) }
        else { defaults.removeObject(forKey: key) }
    }
}

struct GeminiRefreshFailure: Codable, Equatable {
    let observedAt: Date
    let error: GeminiUsageError
    let recoveryConfigured: Bool
    let recoveryScopeVerified: Bool

    func hasSameCause(as other: GeminiRefreshFailure?) -> Bool {
        error == other?.error && recoveryConfigured == other?.recoveryConfigured
            && recoveryScopeVerified == other?.recoveryScopeVerified
    }

    @MainActor var summary: String {
        String(format: "gemini_refresh_failure".l,
               observedAt.formatted(.dateTime.month().day().hour().minute()
                .locale(Locale(identifier: LanguageStore.shared.current.rawValue))), error.message)
    }
}

struct GeminiRefreshDiagnostics {
    let defaults: UserDefaults
    private let key = "gemini.refreshFailure.v1"

    func load() -> GeminiRefreshFailure? {
        guard let data = defaults.data(forKey: key) else { return nil }
        return try? JSONDecoder().decode(GeminiRefreshFailure.self, from: data)
    }

    func save(_ failure: GeminiRefreshFailure?) {
        if let failure, let data = try? JSONEncoder().encode(failure) { defaults.set(data, forKey: key) }
        else { defaults.removeObject(forKey: key) }
    }
}

struct GeminiRecoveryPreferences {
    let defaults: UserDefaults
    private let key = "gemini.automaticReconnect.v1"

    func load() -> GeminiRecoverySource? {
        guard let data = defaults.data(forKey: key),
              let source = try? JSONDecoder().decode(GeminiRecoverySource.self, from: data),
              source.store != nil else { return nil }
        return source
    }

    func save(_ source: GeminiRecoverySource?) {
        if let source, let data = try? JSONEncoder().encode(source) { defaults.set(data, forKey: key) }
        else { defaults.removeObject(forKey: key) }
    }
}

/// Owns credential persistence so a late response cannot restore a disconnected or revoked connection.
@MainActor
final class GeminiConnectionManager {
    struct Dependencies {
        var load: () throws -> GeminiWebSession? = { try GeminiSessionStore.load() }
        var save: (GeminiWebSession, Bool) -> Bool = { GeminiSessionStore.save($0, allowInteraction: $1) }
        var clear: () -> Bool = { GeminiSessionStore.clear() }
        var loadSource: () -> GeminiRecoverySource? = { GeminiRecoveryPreferences(defaults: .standard).load() }
        var saveSource: (GeminiRecoverySource?) -> Void = { GeminiRecoveryPreferences(defaults: .standard).save($0) }
        var fetch: (GeminiWebSession) async throws -> GeminiUsageFetch = { try await GeminiUsageService.fetchSnapshot(session: $0) }
        var read: (GeminiRecoverySource) async throws -> String = { source in
            guard let store = source.store else { throw BrowserConnectionError.browserUnavailable }
            return try await BrowserSessionImporter().cookie(provider: .gemini, store: store,
                                                              consent: true, allowInteraction: false)
        }
        var now: () -> Date = Date.init
        var readTimeoutNanoseconds: UInt64 = 10_000_000_000
        var loadAttempt: () -> GeminiRecoveryAttempt? = { GeminiRecoveryDiagnostics(defaults: .standard).load() }
        var saveAttempt: (GeminiRecoveryAttempt?) -> Void = { GeminiRecoveryDiagnostics(defaults: .standard).save($0) }
        var loadFailure: () -> GeminiRefreshFailure? = { GeminiRefreshDiagnostics(defaults: .standard).load() }
        var saveFailure: (GeminiRefreshFailure?) -> Void = { GeminiRefreshDiagnostics(defaults: .standard).save($0) }
    }

    private let dependencies: Dependencies
    private var generation = UUID()
    private var fetching = false
    private var activeReadID: UUID?
    private var readTask: Task<Void, Never>?
    private var timeoutTask: Task<Void, Never>?
    private var readContinuation: CheckedContinuation<String, Error>?
    private(set) var recoverySource: GeminiRecoverySource?
    private(set) var recoveryAttempt: GeminiRecoveryAttempt?
    private(set) var refreshFailure: GeminiRefreshFailure?
    private var currentFailure: GeminiRefreshFailure?
    static let recoveryCooldown: TimeInterval = 15 * 60

    init(dependencies: Dependencies = Dependencies()) {
        self.dependencies = dependencies
        recoveryAttempt = dependencies.loadAttempt()
        refreshFailure = dependencies.loadFailure()
    }

    func connect(cookie: String, accountIndex: Int, recoverySource: GeminiRecoverySource?) async throws -> GeminiUsageFetch {
        let previousSource = dependencies.loadSource()
        invalidate()
        let revision = generation
        if let recoverySource {
            guard recoverySource.store != nil, recoverySource.accountIndex == accountIndex else {
                throw BrowserConnectionError.browserUnavailable
            }
        }
        let session = try GeminiWebSession(cookie: cookie, accountIndex: accountIndex,
                                           recoveryID: recoverySource?.id, recoveryScope: recoverySource?.scopeFingerprint)
        let result = try await dependencies.fetch(session)
        try ensureCurrent(revision)
        guard dependencies.save(result.session, true) else { throw GeminiUsageError.keychain }
        // Source metadata can preserve a diagnostic even when a failed Keychain read prevented scope verification.
        // It is not used here to grant consent; the caller must still provide an explicitly approved source.
        if previousSource?.accountIndex != accountIndex
            || recoverySource?.matches(store: previousSource?.store, accountIndex: accountIndex) != true {
            recoveryAttempt = nil
            dependencies.saveAttempt(nil)
            refreshFailure = nil
            dependencies.saveFailure(nil)
        }
        var source = recoverySource
        source?.lastAttemptAt = nil
        dependencies.saveSource(source)
        self.recoverySource = source
        currentFailure = nil
        return result
    }

    func disableRecovery() {
        invalidate()
        // Revocation does not depend on successfully unlocking or updating Keychain.
        dependencies.saveSource(nil)
        recoverySource = nil
        recoveryAttempt = nil
        dependencies.saveAttempt(nil)
    }

    func disconnect() -> Bool {
        disableRecovery()
        refreshFailure = nil
        currentFailure = nil
        dependencies.saveFailure(nil)
        return dependencies.clear()
    }

    func fetch(onRecoveryStarted: @MainActor () -> Void = {},
               isEnabled: @escaping @MainActor () -> Bool) async throws -> GeminiUsageFetch? {
        guard isEnabled() else { return nil }
        guard !fetching else { throw CancellationError() }
        fetching = true
        defer { fetching = false }
        let revision = generation
        do {
            let result = try await fetchCurrent(revision: revision, onRecoveryStarted: onRecoveryStarted, isEnabled: isEnabled)
            currentFailure = nil
            return result
        } catch {
            if generation == revision, !Task.isCancelled, !(error is CancellationError), isEnabled() {
                let source = dependencies.loadSource()
                let failure = GeminiRefreshFailure(observedAt: dependencies.now(),
                    error: error as? GeminiUsageError ?? .network, recoveryConfigured: source != nil,
                    recoveryScopeVerified: source != nil && source?.scopeFingerprint == recoverySource?.scopeFingerprint)
                // Record a changed failure once, not a write on every failed minute poll.
                if !failure.hasSameCause(as: currentFailure) {
                    refreshFailure = failure
                    dependencies.saveFailure(failure)
                }
                currentFailure = failure
            }
            throw error
        }
    }

    private func fetchCurrent(revision: UUID, onRecoveryStarted: @MainActor () -> Void,
                              isEnabled: @escaping @MainActor () -> Bool) async throws -> GeminiUsageFetch? {
        guard let session = try dependencies.load() else {
            recoverySource = nil
            if dependencies.loadSource() != nil { throw GeminiUsageError.storedSessionMissing }
            return nil
        }
        // Only restore the form's checked consent after validating its Keychain scope binding.
        recoverySource = matchingSource(for: session)
        do {
            let result = try await dependencies.fetch(session)
            try ensureCurrent(revision, isEnabled: isEnabled)
            if result.session != session, !dependencies.save(result.session, false) { throw GeminiUsageError.keychain }
            clearRecoveryCooldown(for: result.session)
            return result
        } catch GeminiUsageError.authExpired {
            try ensureCurrent(revision, isEnabled: isEnabled)
            guard var source = matchingSource(for: session) else { throw GeminiUsageError.authExpired }
            let now = dependencies.now()
            guard source.lastAttemptAt.map({ now.timeIntervalSince($0) >= Self.recoveryCooldown }) ?? true else {
                throw GeminiUsageError.automaticReconnectNeedsAction
            }
            source.lastAttemptAt = now
            dependencies.saveSource(source)
            recoverySource = source
            recordAttempt(.started, startedAt: now)
            onRecoveryStarted()
            do {
                try ensureCurrent(revision, isEnabled: isEnabled)
                let cookie = try await readCookie(source)
                try ensureCurrent(revision, isEnabled: isEnabled)
                guard matchingSource(for: session)?.id == source.id else { throw CancellationError() }
                let fresh = try GeminiWebSession(cookie: cookie, accountIndex: source.accountIndex,
                                                 recoveryID: source.id, recoveryScope: source.scopeFingerprint)
                let result = try await dependencies.fetch(fresh)
                try ensureCurrent(revision, isEnabled: isEnabled)
                guard matchingSource(for: session)?.id == source.id else { throw CancellationError() }
                guard dependencies.save(result.session, false) else { throw GeminiUsageError.keychain }
                clearRecoveryCooldown(for: result.session)
                recordAttempt(.succeeded, startedAt: now)
                return result
            } catch {
                // A revoked/replaced connection must not have its diagnostics overwritten by late work.
                if generation == revision { recordAttempt(outcome(for: error), startedAt: now) }
                if error is CancellationError { throw CancellationError() }
                if let failure = error as? GeminiUsageError,
                   failure == .rateLimited || failure == .network || failure == .keychain { throw failure }
                throw GeminiUsageError.automaticReconnectNeedsAction
            }
        }
    }

    private enum ReadError: Error { case timedOut, busy }

    private func recordAttempt(_ outcome: GeminiRecoveryAttempt.Outcome, startedAt: Date) {
        recoveryAttempt = GeminiRecoveryAttempt(startedAt: startedAt, outcome: outcome)
        dependencies.saveAttempt(recoveryAttempt)
    }

    private func outcome(for error: Error) -> GeminiRecoveryAttempt.Outcome {
        if error is CancellationError { return .cancelled }
        if let error = error as? ReadError { return error == .timedOut ? .timedOut : .readerBusy }
        if let error = error as? BrowserConnectionError {
            switch error {
            case .accessDenied: return .accessDenied
            case .noSession: return .noSession
            default: return .readFailed
            }
        }
        if let error = error as? GeminiUsageError {
            switch error {
            case .authExpired: return .authRejected
            case .requestRejected: return .requestRejected
            case .responseChanged: return .responseChanged
            case .noLimits: return .noLimits
            case .network: return .network
            case .rateLimited: return .rateLimited
            case .keychain: return .keychain
            default: break
            }
        }
        return .readFailed
    }

    private func clearRecoveryCooldown(for session: GeminiWebSession) {
        // Persist before attempting a read, but retain the cooldown only while recovery is unsuccessful.
        guard var source = matchingSource(for: session), source.lastAttemptAt != nil else { return }
        source.lastAttemptAt = nil
        dependencies.saveSource(source)
        recoverySource = source
    }

    private func matchingSource(for session: GeminiWebSession) -> GeminiRecoverySource? {
        guard let source = dependencies.loadSource(), source.store != nil,
              source.id == session.recoveryID, source.accountIndex == session.accountIndex,
              !source.scopeFingerprint.isEmpty, source.scopeFingerprint == session.recoveryScope else { return nil }
        return source
    }

    private func ensureCurrent(_ revision: UUID, isEnabled: () -> Bool = { true }) throws {
        try Task.checkCancellation()
        guard generation == revision, isEnabled() else { throw CancellationError() }
    }

    private func invalidate() {
        generation = UUID()
        cancelReadWaiter()
    }

    private func readCookie(_ source: GeminiRecoverySource) async throws -> String {
        // Keep a stuck native read occupying this slot even after the UI wait times out.
        guard activeReadID == nil else { throw ReadError.busy }
        try Task.checkCancellation()
        let id = UUID()
        activeReadID = id
        return try await withTaskCancellationHandler {
            try await withCheckedThrowingContinuation { continuation in
                readContinuation = continuation
                let reader = dependencies.read
                readTask = Task { [weak self] in
                    let result: Result<String, Error>
                    do { result = .success(try await reader(source)) }
                    catch { result = .failure(error) }
                    guard let self, self.activeReadID == id else { return }
                    self.activeReadID = nil
                    self.readTask = nil
                    self.finishRead(result)
                }
                let timeout = dependencies.readTimeoutNanoseconds
                timeoutTask = Task { [weak self] in
                    do { try await Task.sleep(nanoseconds: timeout) } catch { return }
                    guard let self, self.activeReadID == id else { return }
                    self.readTask?.cancel()
                    self.finishRead(.failure(ReadError.timedOut))
                }
            }
        } onCancel: {
            Task { @MainActor [weak self] in
                guard self?.activeReadID == id else { return }
                self?.cancelReadWaiter()
            }
        }
    }

    private func cancelReadWaiter() {
        readTask?.cancel()
        finishRead(.failure(CancellationError()))
    }

    private func finishRead(_ result: Result<String, Error>) {
        timeoutTask?.cancel()
        timeoutTask = nil
        let continuation = readContinuation
        readContinuation = nil
        continuation?.resume(with: result)
    }
}
