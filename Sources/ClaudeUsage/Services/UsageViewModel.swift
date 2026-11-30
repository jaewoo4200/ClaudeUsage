import Foundation
import SwiftUI
import Combine

struct UsageDisplayMetric: Identifiable, Equatable {
    let id: String
    let title: String
    let utilization: Double
    let resetsAt: Date?
    let isWeekly: Bool
}

@MainActor
final class UsageViewModel: ObservableObject {
    enum State: Equatable {
        case needsLogin
        case loading
        case loaded(AccountSnapshot)
        case error(String)

        var isLoaded: Bool {
            if case .loaded = self { return true }
            return false
        }
    }

    enum OpenAIState: Equatable {
        case unavailable
        case loading
        case loaded(OpenAIUsageData)
        case error(String)

        var isLoaded: Bool {
            if case .loaded = self { return true }
            return false
        }
    }

    @Published var state: State = .loading
    @Published var openAIState: OpenAIState = .loading
    enum GeminiState: Equatable {
        case needsLogin, loading, loaded(GeminiUsageData), error(String)
        case reconnecting(GeminiUsageData?)
        case stale(GeminiUsageData, message: String, loginRequired: Bool)
        var isLoaded: Bool { if case .loaded = self { return true }; return false }
    }
    @Published var geminiState: GeminiState = .needsLogin
    @Published var geminiLastUpdated: Date?
    @Published private(set) var geminiRecoverySource: GeminiRecoverySource?
    @Published private(set) var geminiRecoveryAttempt: GeminiRecoveryAttempt?
    @Published private(set) var geminiRefreshFailure: GeminiRefreshFailure?
    private let geminiConnection: GeminiConnectionManager
    private let now: () -> Date
    private var geminiConnectionGeneration = UUID()
    private var geminiRetryAfter: Date?
    @Published var lastUpdated: Date?
    @Published var openAILastUpdated: Date?
    @Published var claudeLocalTokenUsage: ClaudeLocalTokenUsage?
    @Published var codexLocalCost: TokenCostEstimate?
    private var lastCodexCostFetchAt: Date?
    @Published var isRefreshing: Bool = false

    private var refreshTask: Task<Void, Never>?
    private var timerTask: Task<Void, Never>?
    private var lastLocalTokenFetchAt: Date?
    private var visibilityObserver: NSObjectProtocol?

    /// 설정 > 표시할 서비스. 꺼진 서비스는 가져오지 않고, 합계·Mimo·기록에서도 뺀다.
    private var showsClaude: Bool { AppSettings.shared.showClaude }
    private var showsCodex: Bool { AppSettings.shared.showCodex }
    private var showsGemini: Bool { AppSettings.shared.showGemini }

    var geminiUsage: GeminiUsageData? {
        switch geminiState {
        case .loaded(let usage), .stale(let usage, _, _): return usage
        case .reconnecting(let usage): return usage
        default: return nil
        }
    }

    var geminiStatusText: String {
        switch geminiState {
        case .loaded: return "logged_in".l
        case .loading: return "loading".l
        case .reconnecting: return "gemini_reconnecting".l
        case .stale: return "gemini_stale".l
        case .error: return "load_failed".l
        case .needsLogin: return "gemini_connect".l
        }
    }

    var geminiLastUpdatedText: String? {
        geminiLastUpdated.map { date in
            String(format: "gemini_last_updated".l,
                   date.formatted(.dateTime.month().day().hour().minute()
                    .locale(Locale(identifier: LanguageStore.shared.current.rawValue))))
        }
    }

    var geminiStatusHelp: String {
        (["Gemini · \(geminiStatusText)"] + [geminiLastUpdatedText].compactMap { $0 }).joined(separator: "\n")
    }

    var geminiMenuBarValue: String {
        if let value = geminiUsage?.primaryUtilization { return "\(Int(value.rounded()))%" }
        switch geminiState {
        case .loading, .reconnecting: return "…"
        case .error, .stale: return "!"
        case .needsLogin, .loaded: return "—"
        }
    }

    var geminiDisplayMetrics: [UsageDisplayMetric] {
        guard let usage = geminiUsage else { return [] }
        return [("five_hour", usage.fiveHour, false), ("seven_day", usage.weekly, true)].compactMap { id, window, weekly in
            guard let window else { return nil }
            return UsageDisplayMetric(id: id, title: id.l, utilization: window.utilization,
                                      resetsAt: window.resetsAt, isWeekly: weekly)
        }
    }

    func connectGemini(cookie: String, accountIndex: Int, recoverySource: GeminiRecoverySource? = nil) async throws {
        let generation = UUID()
        geminiConnectionGeneration = generation
        let result = try await geminiConnection.connect(cookie: cookie, accountIndex: accountIndex, recoverySource: recoverySource)
        guard generation == geminiConnectionGeneration, !Task.isCancelled else { throw CancellationError() }
        geminiRecoverySource = geminiConnection.recoverySource
        geminiRecoveryAttempt = geminiConnection.recoveryAttempt
        geminiRefreshFailure = geminiConnection.refreshFailure
        geminiRetryAfter = nil
        geminiState = .loaded(result.usage)
        geminiLastUpdated = now()
        AppSettings.shared.showGemini = true
    }

    func disableGeminiRecovery() {
        geminiConnectionGeneration = UUID()
        geminiConnection.disableRecovery()
        geminiRecoverySource = nil
        geminiRecoveryAttempt = nil
        geminiRetryAfter = nil
        if case .reconnecting(let usage) = geminiState {
            geminiState = usage.map { .stale($0, message: GeminiUsageError.authExpired.message, loginRequired: true) }
                ?? .needsLogin
        }
    }

    @discardableResult
    func disconnectGemini() -> Bool {
        geminiConnectionGeneration = UUID()
        let cleared = geminiConnection.disconnect()
        geminiRefreshFailure = nil
        geminiRecoverySource = nil
        geminiRecoveryAttempt = nil
        geminiState = cleared ? .needsLogin : .error("gemini_keychain_remove_error".l)
        geminiLastUpdated = nil
        geminiRetryAfter = cleared ? nil : .distantFuture
        UsageNotifications.shared.forget(.gemini)
        return cleared
    }

    init(autoStart: Bool = true, geminiConnection: GeminiConnectionManager? = nil, now: @escaping () -> Date = Date.init) {
        self.now = now
        self.geminiConnection = geminiConnection ?? GeminiConnectionManager()
        geminiRecoverySource = self.geminiConnection.recoverySource
        geminiRecoveryAttempt = self.geminiConnection.recoveryAttempt
        geminiRefreshFailure = self.geminiConnection.refreshFailure
        let isRunningTests = ProcessInfo.processInfo.environment["XCTestConfigurationFilePath"] != nil
        if autoStart && !isRunningTests {
            bootstrap()
        }
    }

    var snapshot: AccountSnapshot? {
        if case .loaded(let s) = state { return s }
        return nil
    }

    var openAIUsage: OpenAIUsageData? {
        if case .loaded(let usage) = openAIState { return usage }
        return nil
    }

    var fiveHourUtilization: Double { snapshot?.usage.fiveHour?.utilization ?? 0 }
    var sevenDayUtilization: Double { snapshot?.usage.sevenDay?.utilization ?? 0 }
    var fiveHourResetsAt: Date? { snapshot?.usage.fiveHour?.resetsAt }
    var sevenDayResetsAt: Date? { snapshot?.usage.sevenDay?.resetsAt }

    // Verified Ultra accounts have no session window. Zero is still a real limit reading.
    var claudePrimaryUtilization: Double? {
        snapshot?.usage.fiveHour?.utilization ?? snapshot?.usage.sevenDay?.utilization
    }

    var claudeMenuBarValue: String {
        if let utilization = claudePrimaryUtilization { return "\(Int(round(utilization)))%" }
        switch state {
        case .loading: return "…"
        case .error: return "!"
        case .needsLogin, .loaded: return "—"
        }
    }

    // Claude Design (Anthropic 내부 코드네임 = omelette)
    var claudeDesignUtilization: Double { snapshot?.usage.sevenDayOmelette?.utilization ?? 0 }
    var claudeDesignResetsAt: Date? { snapshot?.usage.sevenDayOmelette?.resetsAt }
    var hasClaudeDesign: Bool { snapshot?.usage.sevenDayOmelette != nil }

    // Claude Fable: new model-specific usage counter from claude.ai.
    var claudeFableUtilization: Double { snapshot?.usage.sevenDayFable?.utilization ?? 0 }
    var claudeFableResetsAt: Date? { snapshot?.usage.sevenDayFable?.resetsAt ?? snapshot?.usage.sevenDay?.resetsAt }
    var hasClaudeFable: Bool { snapshot?.usage.sevenDayFable != nil }

    var claudeWeeklyBreakdown: UsageBreakdown? {
        guard let breakdown = snapshot?.usage.sevenDayBreakdown, !breakdown.rows.isEmpty else { return nil }
        return breakdown
    }

    var claudeDisplayMetrics: [UsageDisplayMetric] {
        guard let usage = snapshot?.usage else { return [] }
        var metrics: [UsageDisplayMetric] = []
        if let window = usage.fiveHour {
            metrics.append(UsageDisplayMetric(
                id: "five_hour",
                title: "five_hour".l,
                utilization: window.utilization,
                resetsAt: window.resetsAt,
                isWeekly: false
            ))
        }
        if let window = usage.sevenDay {
            metrics.append(UsageDisplayMetric(
                id: "seven_day",
                title: "seven_day".l,
                utilization: window.utilization,
                resetsAt: window.resetsAt,
                isWeekly: true
            ))
        }

        if let claudeDesign = usage.sevenDayOmelette {
            metrics.append(
                UsageDisplayMetric(
                    id: "seven_day_omelette",
                    title: "claude_design".l,
                    utilization: claudeDesign.utilization,
                    resetsAt: claudeDesign.resetsAt,
                    isWeekly: true
                )
            )
        }

        if let claudeFable = usage.sevenDayFable {
            metrics.append(
                UsageDisplayMetric(
                    id: "seven_day_fable",
                    title: "claude_fable".l,
                    utilization: claudeFable.utilization,
                    resetsAt: claudeFable.resetsAt ?? usage.sevenDay?.resetsAt,
                    isWeekly: true
                )
            )
        }

        let dynamicMetrics = usage.additionalSevenDayWindows
            .sorted { $0.key < $1.key }
            .map { entry in
                UsageDisplayMetric(
                    id: entry.key,
                    title: dynamicSevenDayTitle(for: entry.key),
                    utilization: entry.value.utilization,
                    resetsAt: entry.value.resetsAt,
                    isWeekly: true
                )
            }
        metrics.append(contentsOf: dynamicMetrics)
        return metrics
    }

    var displayMetrics: [UsageDisplayMetric] { claudeDisplayMetrics }

    var openAIDisplayMetrics: [UsageDisplayMetric] {
        openAIDisplayMetrics(includingSpark: true)
    }

    func openAIDisplayMetrics(includingSpark: Bool) -> [UsageDisplayMetric] {
        guard let openAIUsage else { return [] }
        return openAIUsage.counters
            .filter { includingSpark || !isSparkCounter($0) }
            .map { counter in
                let windowTitle = counter.kind.isWeekly ? "seven_day".l : "five_hour".l
                let title: String
                if let name = counter.name, !name.isEmpty {
                    title = "\(name) · \(windowTitle)"
                } else {
                    title = windowTitle
                }
                return UsageDisplayMetric(
                    id: counter.id,
                    title: title,
                    utilization: counter.window.usedPercent,
                    resetsAt: counter.window.resetDate(),
                    isWeekly: counter.kind.isWeekly
                )
            }
    }

    private func isSparkCounter(_ counter: OpenAIUsageCounter) -> Bool {
        let identity = "\(counter.id) \(counter.name ?? "")".lowercased()
        return identity.contains("codex-spark")
            || identity.contains("codex_spark")
            || identity.contains("codex spark")
    }

    var openAIPrimaryUtilization: Double {
        openAIUsage?.rateLimit?.primaryWindow?.usedPercent ?? 0
    }

    var currentHistorySnapshot: UsageHistorySnapshot {
        historySnapshot(includingSpark: AppSettings.shared.showOpenAISparkLimits)
    }

    func todayTokenSummary(
        localCollectionEnabled: Bool,
        now: Date = Date(),
        calendar: Calendar = .current
    ) -> TodayTokenSummary {
        let claude: TodayTokenState
        if !showsClaude {
            claude = .hidden
        } else if !localCollectionEnabled {
            claude = .disabled
        } else if let count = claudeLocalTokenUsage?.tokens(on: now, calendar: calendar) {
            claude = .available(count)
        } else {
            claude = .pending
        }

        let codex: TodayTokenState
        if !showsCodex {
            codex = .hidden
        } else if let count = openAIUsage?.tokenActivity?.tokens(on: now, calendar: calendar) {
            codex = .available(count)
        } else {
            switch openAIState {
            case .loading, .loaded: codex = .pending
            case .unavailable, .error: codex = .unavailable
            }
        }
        return TodayTokenSummary(
            claude: claude,
            codex: codex,
            latestCodexBucket: showsCodex ? openAIUsage?.tokenActivity?.latestBucket(before: now, calendar: calendar) : nil
        )
    }

    func historySnapshot(includingSpark: Bool, now: Date = Date()) -> UsageHistorySnapshot {
        var claudeModelCounters: [UsageHistoryCounter] = []
        if let design = snapshot?.usage.sevenDayOmelette {
            claudeModelCounters.append(
                UsageHistoryCounter(
                    id: "seven_day_omelette",
                    label: "Claude Design",
                    utilization: design.utilization
                )
            )
        }
        if let fable = snapshot?.usage.sevenDayFable {
            claudeModelCounters.append(
                UsageHistoryCounter(
                    id: "seven_day_fable",
                    label: "Claude Fable",
                    utilization: fable.utilization
                )
            )
        }
        let additionalClaudeWindows: [String: UsageWindow] = snapshot?.usage.additionalSevenDayWindows ?? [:]
        for (id, window) in additionalClaudeWindows {
            claudeModelCounters.append(
                UsageHistoryCounter(
                    id: id,
                    label: dynamicSevenDayTitle(for: id),
                    utilization: window.utilization
                )
            )
        }
        claudeModelCounters.sort { $0.id < $1.id }

        let allOpenAICounters: [OpenAIUsageCounter] = openAIUsage?.counters ?? []
        let openAIModelCounters: [UsageHistoryCounter] = allOpenAICounters
            .filter { $0.scope != .standard }
            .filter { includingSpark || !isSparkCounter($0) }
            .map { counter in
                let window = counter.kind.isWeekly ? "weekly" : "5-hour"
                return UsageHistoryCounter(
                    id: counter.id,
                    label: "\(counter.name ?? "Codex model") · \(window)",
                    utilization: counter.window.usedPercent
                )
            }

        // 숨긴 서비스는 기록·Mimo 기분·위젯 요약에 넣지 않는다
        let claudeOn = showsClaude && state.isLoaded
        let codexOn = showsCodex && openAIState.isLoaded
        return UsageHistorySnapshot(
            claudeFiveHour: claudeOn ? snapshot?.usage.fiveHour?.utilization : nil,
            claudeWeekly: claudeOn ? snapshot?.usage.sevenDay?.utilization : nil,
            claudeModelMaximum: showsClaude ? claudeModelCounters.map(\.utilization).max() : nil,
            openAIFiveHour: codexOn ? openAIUsage?.rateLimit?.primaryWindow?.usedPercent : nil,
            openAIWeekly: codexOn ? openAIUsage?.rateLimit?.secondaryWindow?.usedPercent : nil,
            openAIModelMaximum: showsCodex ? openAIModelCounters.map(\.utilization).max() : nil,
            claudeTodayTokens: showsClaude ? claudeLocalTokenUsage?.tokens(on: now) : nil,
            openAITodayTokens: showsCodex ? openAIUsage?.tokenActivity?.tokens(on: now) : nil,
            claudeModelCounters: showsClaude ? claudeModelCounters : [],
            openAIModelCounters: showsCodex ? openAIModelCounters : [],
            geminiFiveHour: showsGemini && geminiState.isLoaded ? geminiUsage?.fiveHour?.utilization : nil,
            geminiWeekly: showsGemini && geminiState.isLoaded ? geminiUsage?.weekly?.utilization : nil
        )
    }

    var hasAnyLoadedProvider: Bool {
        (showsClaude && state.isLoaded) || (showsCodex && openAIState.isLoaded) || (showsGemini && geminiState.isLoaded)
    }

    var highestPrimaryUtilization: Double {
        [showsClaude ? claudePrimaryUtilization : nil,
         showsCodex && openAIState.isLoaded ? openAIPrimaryUtilization : nil,
         showsGemini ? geminiUsage?.primaryUtilization : nil]
            .compactMap { $0 }
            .max() ?? 0
    }

    var openAIPlanDisplayName: String { openAIUsage?.planDisplayName ?? "—" }
    var openAIPlanCompactName: String { openAIUsage?.planCompactName ?? "—" }

    var plan: Plan { snapshot?.organization.plan ?? .unknown }
    var organizationName: String? { snapshot?.organization.name }

    func bootstrap() {
        state = CookieStore.load() == nil ? .needsLogin : .loading
        openAIState = OpenAIUsageService.hasLocalSession() ? .loading : .unavailable
        // 서비스를 다시 켜면 다음 주기(1분)를 기다리지 않고 바로 가져온다
        visibilityObserver = NotificationCenter.default.addObserver(
            forName: AppSettings.providerVisibilityChanged, object: nil, queue: .main
        ) { [weak self] _ in
            Task { @MainActor in
                UsageNotifications.shared.forgetHiddenProviders()
                self?.refreshNow()
            }
        }
        startAutoRefresh()
    }

    func onLoggedIn(cookie: String) {
        guard CookieStore.save(cookie) else {
            state = .error("login_keychain_error".l)
            return
        }
        state = .loading
        startAutoRefresh()
    }

    func logout() {
        CookieStore.clear()
        UsageNotifications.shared.forget(.claude)
        state = .needsLogin
        lastUpdated = nil
    }

    func refreshNow() {
        refreshTask?.cancel()
        refreshTask = Task { [weak self] in
            await self?.fetch()
        }
    }

    private func startAutoRefresh() {
        timerTask?.cancel()
        timerTask = Task { [weak self] in
            await self?.fetch()
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 60 * 1_000_000_000)
                if Task.isCancelled { break }
                await self?.fetch()
            }
        }
    }

    private func fetch() async {
        guard !isRefreshing else { return }
        isRefreshing = true
        defer { isRefreshing = false }

        let shouldRecordHistory = AppSettings.shared.usageHistoryEnabled
        let shouldCollectClaudeTokens = shouldRecordHistory && showsClaude
        let shouldCollectCodexCost = shouldRecordHistory && showsCodex
        // 꺼진 서비스는 가져오지 않는다(네트워크 요청·Codex 실행 없음)
        async let claudeFetch: Void = fetchClaudeIfShown()
        async let openAIFetch: Void = fetchOpenAIIfShown()
        async let geminiFetch: Void = fetchGeminiIfShown()
        async let localTokenFetch: ClaudeLocalTokenUsage? = fetchLocalClaudeTokens(enabled: shouldCollectClaudeTokens)
        async let localCostFetch: TokenCostEstimate? = fetchLocalCodexCost(enabled: shouldCollectCodexCost)
        let (_, _, _, localTokens, localCost) = await (claudeFetch, openAIFetch, geminiFetch, localTokenFetch, localCostFetch)

        claudeLocalTokenUsage = AppSettings.shared.usageHistoryEnabled && showsClaude ? localTokens : nil
        codexLocalCost = AppSettings.shared.usageHistoryEnabled && showsCodex ? localCost : nil
        if shouldRecordHistory {
            UsageHistoryStore.shared.record(currentHistorySnapshot)
        }
    }

    private func fetchLocalClaudeTokens(enabled: Bool) async -> ClaudeLocalTokenUsage? {
        guard enabled else { lastLocalTokenFetchAt = nil; return nil }
        let now = Date()
        if let lastLocalTokenFetchAt,
           Calendar.current.isDate(lastLocalTokenFetchAt, inSameDayAs: now),
           now.timeIntervalSince(lastLocalTokenFetchAt) < 5 * 60 {
            return claudeLocalTokenUsage
        }
        let usage = await ClaudeLocalTokenUsageService.fetch(now: now)
        lastLocalTokenFetchAt = now
        return usage
    }

    private func fetchLocalCodexCost(enabled: Bool) async -> TokenCostEstimate? {
        guard enabled else { lastCodexCostFetchAt = nil; return nil }
        let now = Date()
        if let lastCodexCostFetchAt, Calendar.current.isDate(lastCodexCostFetchAt, inSameDayAs: now),
           now.timeIntervalSince(lastCodexCostFetchAt) < 5 * 60 { return codexLocalCost }
        let value = await CodexLocalCostService.fetch(now: now)
        lastCodexCostFetchAt = now
        return value
    }

    private func fetchClaudeIfShown() async {
        guard showsClaude else { return }
        await fetchClaude()
    }

    private func fetchOpenAIIfShown() async {
        guard showsCodex else { return }
        await fetchOpenAI()
    }

    func fetchGeminiIfShown() async {
        guard showsGemini else { return }
        guard geminiRetryAfter.map({ $0 <= now() }) ?? true else { return }
        let previousState = geminiState
        let cachedUsage = geminiUsage
        if case .needsLogin = geminiState { geminiState = .loading }
        let generation = geminiConnectionGeneration
        var recoveryStarted = false
        defer {
            if generation == geminiConnectionGeneration {
                geminiRecoveryAttempt = geminiConnection.recoveryAttempt
                geminiRefreshFailure = geminiConnection.refreshFailure
            }
            if recoveryStarted, generation == geminiConnectionGeneration, case .reconnecting = geminiState {
                geminiState = cachedUsage.map {
                    .stale($0, message: "gemini_refresh_interrupted".l, loginRequired: false)
                } ?? previousState
            }
        }
        do {
            let result = try await geminiConnection.fetch(onRecoveryStarted: { [weak self] in
                guard let self, !Task.isCancelled, self.showsGemini,
                      generation == self.geminiConnectionGeneration else { return }
                recoveryStarted = true
                self.geminiRecoveryAttempt = self.geminiConnection.recoveryAttempt
                self.geminiState = .reconnecting(cachedUsage)
            }) { AppSettings.shared.showGemini }
            guard !Task.isCancelled, showsGemini, generation == geminiConnectionGeneration else { return }
            geminiRecoverySource = geminiConnection.recoverySource
            guard let result else {
                geminiState = .needsLogin
                geminiLastUpdated = nil
                return
            }
            geminiRetryAfter = nil
            geminiState = .loaded(result.usage)
            geminiLastUpdated = now()
            await UsageNotifications.shared.success(provider: .gemini, metrics: geminiDisplayMetrics)
        } catch {
            guard !Task.isCancelled, showsGemini, generation == geminiConnectionGeneration else { return }
            if error is CancellationError { return }
            geminiRecoverySource = geminiConnection.recoverySource
            let failure = error as? GeminiUsageError ?? .network
            if failure == .rateLimited { geminiRetryAfter = now().addingTimeInterval(5 * 60) }
            if failure == .automaticReconnectNeedsAction {
                geminiRetryAfter = (geminiRecoverySource?.lastAttemptAt ?? now())
                    .addingTimeInterval(GeminiConnectionManager.recoveryCooldown)
            }
            let loginRequired = failure == .authExpired || failure == .automaticReconnectNeedsAction
                || failure == .storedSessionMissing
            geminiState = cachedUsage.map { .stale($0, message: failure.message, loginRequired: loginRequired) }
                ?? .error(failure.message)
            await UsageNotifications.shared.failure(provider: .gemini, loginRequired: loginRequired)
        }
    }

    private func fetchClaude() async {
        guard CookieStore.load() != nil else {
            state = .needsLogin
            return
        }
        do {
            let snapshot = try await UsageService.fetchSnapshot()
            state = .loaded(snapshot)
            lastUpdated = Date()
            await UsageNotifications.shared.success(provider: .claude, metrics: claudeDisplayMetrics)
        } catch UsageError.noCookie {
            state = .needsLogin
        } catch UsageError.authExpired {
            state = .needsLogin
            CookieStore.clear()
            await UsageNotifications.shared.failure(provider: .claude, loginRequired: true)
        } catch let e as UsageError {
            guard !Task.isCancelled else { return }
            await UsageNotifications.shared.failure(provider: .claude, loginRequired: false)
            if case .loaded = state {
                // 잠시 실패 — 마지막 데이터 유지
            } else {
                state = .error(describe(e))
            }
        } catch {
            guard !Task.isCancelled else { return }
            state = .error(error.localizedDescription)
            await UsageNotifications.shared.failure(provider: .claude, loginRequired: false)
        }
    }

    private func fetchOpenAI() async {
        do {
            let usage = try await OpenAIUsageService.fetchUsage()
            openAIState = .loaded(usage)
            openAILastUpdated = Date()
            await UsageNotifications.shared.success(
                provider: .codex,
                metrics: openAIDisplayMetrics(includingSpark: AppSettings.shared.showOpenAISparkLimits)
            )
        } catch OpenAIUsageError.notConnected {
            openAIState = .unavailable
        } catch OpenAIUsageError.authExpired {
            openAIState = .error("openai_session_expired".l)
            await UsageNotifications.shared.failure(provider: .codex, loginRequired: true)
        } catch let error as OpenAIUsageError {
            guard !Task.isCancelled else { return }
            await UsageNotifications.shared.failure(provider: .codex, loginRequired: false)
            if openAIState.isLoaded {
                return
            }
            openAIState = .error(describe(error))
        } catch {
            guard !Task.isCancelled else { return }
            await UsageNotifications.shared.failure(provider: .codex, loginRequired: false)
            if !openAIState.isLoaded {
                openAIState = .error(error.localizedDescription)
            }
        }
    }

    private func describe(_ e: UsageError) -> String {
        switch e {
        case .noCookie: return "no_cookie".l
        case .authExpired: return "session_expired".l
        case .network(let m): return "network_error_prefix".l + m
        case .decode: return "decode_failed".l
        }
    }

    private func describe(_ error: OpenAIUsageError) -> String {
        switch error {
        case .notConnected: return "openai_not_connected".l
        case .authExpired: return "openai_session_expired".l
        case .network(let message): return "network_error_prefix".l + message
        case .decode: return "openai_decode_failed".l
        }
    }

    private func dynamicSevenDayTitle(for key: String) -> String {
        let normalized = key.lowercased()
        if normalized.contains("fable") { return "claude_fable".l }
        if normalized.contains("omelette") { return "claude_design".l }

        let rawName = normalized
            .replacingOccurrences(of: "seven_day_", with: "")
            .replacingOccurrences(of: "_usage", with: "")
        let words = rawName
            .split(separator: "_")
            .map { $0.prefix(1).uppercased() + String($0.dropFirst()) }
        return words.isEmpty ? "seven_day".l : words.joined(separator: " ")
    }
}
