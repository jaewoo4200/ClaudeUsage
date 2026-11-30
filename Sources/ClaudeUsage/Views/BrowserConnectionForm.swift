import SwiftUI
import SweetCookieKit

@MainActor
final class BrowserConnectionModel: ObservableObject {
    @Published var browser: Browser = .chrome
    @Published var stores: [BrowserCookieStore] = []
    @Published var selectedStore: BrowserCookieStore?
    @Published var consent = false
    @Published var automaticRecoveryConsent = false
    @Published var manual = false
    @Published var secret = ""
    @Published var accountIndex = 0
    @Published var busy = false
    @Published var discovering = false
    @Published var message: String?
    private let importer: BrowserSessionImporter
    private var approvedRecoverySource: GeminiRecoverySource?
    private var operation: Task<Void, Never>?
    private var generation = UUID()
    private var discoveryGeneration = UUID()

    init(importer: BrowserSessionImporter = BrowserSessionImporter(), preferredSource: GeminiRecoverySource? = nil) {
        self.importer = importer
        approvedRecoverySource = preferredSource
        if let preferredSource, let store = preferredSource.store {
            browser = store.browser
            selectedStore = store
            stores = [store]
            accountIndex = preferredSource.accountIndex
            automaticRecoveryConsent = true
        }
    }

    var canConnect: Bool { consent && !busy && (manual ? !secret.isEmpty : selectedStore != nil && !discovering) }

    func selectionChanged() {
        consent = false
        automaticRecoveryConsent = !manual
            && approvedRecoverySource?.matches(store: selectedStore, accountIndex: accountIndex) == true
            && selectedStore?.browser == browser
        message = nil
    }

    func reloadProfiles() async {
        guard !busy else { return }
        let id = UUID()
        discoveryGeneration = id
        let browser = browser
        discovering = true
        let found = await Task.detached(priority: .utility) { [importer] in importer.discover(browser) }.value
        guard discoveryGeneration == id, !Task.isCancelled else { return }
        stores = found
        if let previous = selectedStore {
            selectedStore = found.first { $0.browser == previous.browser && $0.profile.id == previous.profile.id
                && $0.kind == previous.kind && $0.databaseURL?.standardizedFileURL == previous.databaseURL?.standardizedFileURL }
            if selectedStore == nil { consent = false; automaticRecoveryConsent = false }
        } else {
            selectedStore = found.first; consent = false; automaticRecoveryConsent = false
        }
        discovering = false
    }

    func connect(provider: BrowserSessionProvider,
                 accept: @escaping @MainActor (String, Int, GeminiRecoverySource?) async throws -> Void) {
        guard canConnect else { return }
        let id = UUID()
        generation = id
        let consent = consent, manual = manual, secret = secret, store = selectedStore, account = accountIndex
        let automaticRecoveryConsent = automaticRecoveryConsent
        busy = true
        message = nil
        operation = Task { @MainActor in
            defer { if generation == id { busy = false; self.secret = "" } }
            do {
                let cookie: String
                if manual {
                    if provider == .claude {
                        guard let value = BrowserSession.cookie(from: secret) else { throw BrowserConnectionError.noSession }
                        cookie = value
                    } else { cookie = try GeminiWebSession(cookie: secret, accountIndex: account).cookie }
                } else {
                    guard let store else { throw BrowserConnectionError.noSession }
                    cookie = try await importer.cookie(provider: provider, store: store, consent: consent)
                }
                try Task.checkCancellation()
                guard generation == id else { return }
                let recoverySource: GeminiRecoverySource?
                if provider == .gemini, !manual, automaticRecoveryConsent, let store {
                    if approvedRecoverySource?.matches(store: store, accountIndex: account) == true {
                        recoverySource = approvedRecoverySource
                    } else {
                        recoverySource = try GeminiRecoverySource(store: store, accountIndex: account, consent: true)
                    }
                } else { recoverySource = nil }
                try await accept(cookie, account, recoverySource)
                try Task.checkCancellation()
                guard generation == id else { return }
                approvedRecoverySource = recoverySource
                message = "browser_connected".l
            } catch {
                guard !Task.isCancelled, generation == id else { return }
                if let error = error as? BrowserConnectionError { message = error.message }
                else if let error = error as? GeminiUsageError { message = error.message }
                else { message = "login_session_rejected".l }
            }
        }
    }

    func openLogin(provider: BrowserSessionProvider) {
        guard !busy else { return }
        let id = UUID()
        generation = id
        busy = true
        message = nil
        operation = Task { @MainActor in
            defer { if generation == id { busy = false } }
            do {
                try await BrowserSessionImporter.openLogin(browser: browser, store: selectedStore,
                                                           provider: provider, accountIndex: accountIndex)
            } catch {
                guard !Task.isCancelled, generation == id else { return }
                message = BrowserConnectionError.browserUnavailable.message
            }
        }
    }

    func cancel() {
        generation = UUID()
        discoveryGeneration = UUID()
        operation?.cancel()
        operation = nil
        secret = ""
        consent = false
        automaticRecoveryConsent = false
        approvedRecoverySource = nil
        busy = false
    }
}

struct BrowserConnectionForm: View {
    let provider: BrowserSessionProvider
    @ObservedObject var model: BrowserConnectionModel
    let onConnect: @MainActor (String, Int, GeminiRecoverySource?) async throws -> Void
    var onCancel: (() -> Void)?
    var onDisconnect: (() -> Void)?
    var recoverySource: GeminiRecoverySource?
    var recoveryAttempt: GeminiRecoveryAttempt?
    var refreshFailure: GeminiRefreshFailure?
    var onDisableRecovery: (() -> Void)?

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            Label(provider == .claude ? "Claude · \("login_browser_session".l)" : "gemini_web_subscription".l,
                  systemImage: "person.crop.circle")
                .font(.headline)
            if let recoverySource, let onDisableRecovery {
                HStack(alignment: .top) {
                    Text(String(format: "gemini_reconnect_source".l, recoverySource.label, recoverySource.accountIndex))
                        .font(.caption).foregroundStyle(.secondary)
                        .lineLimit(2).help(recoverySource.label)
                        .fixedSize(horizontal: false, vertical: true)
                    Spacer(minLength: 4)
                    Button { model.cancel(); onDisableRecovery() } label: {
                        Image(systemName: "stop.circle")
                    }
                    .help("gemini_reconnect_disable".l)
                    .accessibilityLabel("gemini_reconnect_disable".l)
                }
            }
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    Picker("browser_label".l, selection: $model.browser) {
                        ForEach(BrowserSessionImporter.supportedBrowsers, id: \.self) { browser in
                            Text(browser.displayName).tag(browser)
                        }
                    }
                    HStack {
                        Picker("browser_profile".l, selection: $model.selectedStore) {
                            if model.stores.isEmpty { Text("browser_no_profiles".l).tag(Optional<BrowserCookieStore>.none) }
                            ForEach(model.stores, id: \.self) { store in
                                Text(store.label).tag(Optional(store))
                            }
                        }
                        Button { Task { await model.reloadProfiles() } } label: {
                            Image(systemName: "arrow.clockwise").frame(width: 20, height: 20)
                        }
                        .help("browser_reload_profiles".l)
                        .disabled(model.discovering)
                    }
                    if provider == .gemini {
                        Stepper(value: $model.accountIndex, in: 0...9) {
                            Text(String(format: "gemini_account_index".l, model.accountIndex))
                        }
                    }
                    Button { model.openLogin(provider: provider) } label: {
                        Label("browser_open_selected".l, systemImage: "arrow.up.forward.app")
                    }
                    Divider()
                    Text("browser_one_time_connection".l).font(.subheadline.weight(.semibold))
                    Toggle("browser_session_consent".l, isOn: $model.consent)
                        .fixedSize(horizontal: false, vertical: true)
                        .accessibilityIdentifier("browser-one-time-consent")
                    if provider == .gemini, !model.manual {
                        Divider()
                        Text("gemini_automatic_connection".l).font(.subheadline.weight(.semibold))
                        Toggle("gemini_reconnect_consent".l, isOn: $model.automaticRecoveryConsent)
                            .fixedSize(horizontal: false, vertical: true)
                            .accessibilityIdentifier("gemini-automatic-recovery-consent")
                        Text("gemini_reconnect_scope".l).font(.caption).foregroundStyle(.secondary)
                            .fixedSize(horizontal: false, vertical: true)
                        if let recoveryAttempt {
                            Text(recoveryAttempt.summary).font(.caption).foregroundStyle(.secondary)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                    }
                    Text(provider == .gemini ? "browser_gemini_privacy".l : "browser_claude_privacy".l)
                        .font(.callout).foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                    if let refreshFailure {
                        Text(refreshFailure.summary).font(.caption).foregroundStyle(.secondary)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                    DisclosureGroup("browser_manual".l, isExpanded: $model.manual) {
                        VStack(alignment: .leading, spacing: 10) {
                            SecureField(provider == .claude ? "claude.ai sessionKey" : "gemini_cookie_header".l, text: $model.secret)
                                .textFieldStyle(.roundedBorder)
                                .accessibilityIdentifier("browser-manual-session-input")
                            if provider == .claude {
                                Text("login_session_steps".l).font(.caption).textSelection(.enabled)
                                    .fixedSize(horizontal: false, vertical: true)
                            } else if let help = Bundle.main.url(forResource: "GeminiConnectionHelp", withExtension: "html") {
                                Button("gemini_connection_help".l) { NSWorkspace.shared.open(help) }
                            }
                        }.padding(.top, 8)
                    }
                }
                .disabled(model.busy)
                .padding(.trailing, 4)
            }
            .scrollIndicators(.visible)
            if let message = model.message {
                Text(message).font(.callout).fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("browser-connection-result")
            }
            HStack {
                if let onCancel { Button("login_cancel".l, action: onCancel).keyboardShortcut(.cancelAction) }
                if let onDisconnect { Button("gemini_disconnect".l) { model.cancel(); onDisconnect() } }
                Spacer(minLength: 8)
                if model.busy { ProgressView().controlSize(.small) }
                Button("browser_connect_selected".l) { model.connect(provider: provider, accept: onConnect) }
                    .disabled(!model.canConnect)
                    .keyboardShortcut(.defaultAction)
            }
        }
        .padding(24)
        .frame(width: 470, height: 560)
        .background(Color(nsColor: .windowBackgroundColor))
        .task { await model.reloadProfiles() }
        .onChange(of: model.browser) { _ in
            model.stores = []; model.selectedStore = nil; model.selectionChanged()
            Task { await model.reloadProfiles() }
        }
        .onChange(of: model.selectedStore) { _ in
            model.selectionChanged()
        }
        .onChange(of: model.accountIndex) { _ in
            model.selectionChanged()
        }
        .onChange(of: model.manual) { _ in
            model.secret = ""; model.selectionChanged()
        }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            Task { await model.reloadProfiles() }
        }
        .onDisappear { model.cancel() }
    }
}
