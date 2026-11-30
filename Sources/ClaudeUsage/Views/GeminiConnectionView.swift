import SwiftUI
import AppKit

struct GeminiConnectionStatus: View {
    var compact = false
    var onConnect: () -> Void = {}
    @EnvironmentObject var vm: UsageViewModel

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            switch vm.geminiState {
            case .loaded:
                EmptyView()
            case .loading:
                ProgressView().controlSize(.small)
            case .reconnecting:
                Label("gemini_reconnecting".l, systemImage: "arrow.triangle.2.circlepath")
                lastUpdated
            case .stale(_, let message, let loginRequired):
                Label("gemini_stale".l, systemImage: "clock.badge.exclamationmark")
                    .help(message)
                lastUpdated
                Text(message).font(.system(size: compact ? 10 : 11))
                    .fixedSize(horizontal: false, vertical: true)
                if loginRequired { connectButton }
            case .error(let message):
                Text(message).fixedSize(horizontal: false, vertical: true)
                connectButton
            case .needsLogin:
                connectButton
            }
        }
        .font(.system(size: compact ? 11 : 12))
        .foregroundStyle(.secondary)
        .fixedSize(horizontal: false, vertical: true)
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.vertical, 8)
    }

    @ViewBuilder
    private var lastUpdated: some View {
        if let text = vm.geminiLastUpdatedText {
            Text(text)
                .font(.system(size: compact ? 10 : 11))
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var connectButton: some View {
        Button {
            onConnect()
            GeminiConnectionWindow.shared.present(vm: vm)
        } label: {
            Label("gemini_connect".l, systemImage: "link")
        }
        .buttonStyle(.borderless)
        .accessibilityIdentifier("gemini-connect-action")
    }
}

struct GeminiWidgetStatusButton: View {
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var theme: ThemeStore

    var body: some View {
        GeminiWidgetStatusControl(vm: vm,
            color: NSColor(vm.geminiState.isLoaded ? theme.current.tokens.ok : theme.current.tokens.textSecondary))
            .frame(width: 16, height: 16)
    }
}

// Native tracking keeps this small target separate from the widget's window-drag gesture.
struct GeminiWidgetStatusControl: NSViewRepresentable {
    let vm: UsageViewModel
    let color: NSColor

    func makeCoordinator() -> Coordinator { Coordinator() }

    func makeNSView(context: Context) -> NSButton {
        let button = NSButton(title: "", target: context.coordinator, action: #selector(Coordinator.toggle(_:)))
        button.isBordered = false
        button.imagePosition = .imageOnly
        button.imageScaling = .scaleNone
        button.focusRingType = .none
        button.identifier = NSUserInterfaceItemIdentifier("gemini-widget-status")
        button.setAccessibilityIdentifier("gemini-widget-status")
        return button
    }

    func updateNSView(_ button: NSButton, context: Context) {
        context.coordinator.vm = vm
        let symbol: String
        switch vm.geminiState {
        case .loaded: symbol = "circle.fill"
        case .loading, .reconnecting: symbol = "arrow.triangle.2.circlepath"
        case .stale, .error: symbol = "exclamationmark.circle"
        case .needsLogin: symbol = "link"
        }
        button.image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)?
            .withSymbolConfiguration(.init(pointSize: vm.geminiState.isLoaded ? 5 : 11, weight: .medium))
        button.contentTintColor = color
        button.toolTip = vm.geminiStatusHelp
        button.setAccessibilityLabel("gemini_connection_status".l)
        button.setAccessibilityValue(vm.geminiStatusHelp)
    }

    static func dismantleNSView(_ button: NSButton, coordinator: Coordinator) {
        coordinator.popover.performClose(nil)
        coordinator.popover.contentViewController = nil
    }

    final class Coordinator: NSObject {
        var vm: UsageViewModel?
        let popover = NSPopover()

        @objc func toggle(_ button: NSButton) {
            if popover.isShown { popover.performClose(nil); return }
            guard let vm else { return }
            let host = NSHostingController(rootView: GeminiConnectionDetails { [weak self] in
                self?.popover.performClose(nil)
            }.environmentObject(vm))
            popover.behavior = .transient
            popover.animates = false
            popover.contentViewController = host
            popover.contentSize = host.view.fittingSize
            popover.show(relativeTo: button.bounds, of: button, preferredEdge: .maxY)
        }
    }
}

struct GeminiConnectionDetails: View {
    var onConnect: () -> Void = {}
    @EnvironmentObject var vm: UsageViewModel

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("gemini_connection_status".l).font(.system(size: 13, weight: .semibold))
            if vm.geminiState.isLoaded {
                Text(vm.geminiStatusText).font(.system(size: 12))
                if let text = vm.geminiLastUpdatedText {
                    Text(text).font(.system(size: 11)).foregroundStyle(.secondary)
                }
            } else {
                GeminiConnectionStatus(onConnect: onConnect)
            }
            if let attempt = vm.geminiRecoveryAttempt {
                Text(attempt.summary).font(.system(size: 11)).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
            if let failure = vm.geminiRefreshFailure {
                Text(failure.summary).font(.system(size: 11)).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .fixedSize(horizontal: false, vertical: true)
        .padding(14)
        .frame(width: 280, alignment: .leading)
        .accessibilityElement(children: .contain)
        .accessibilityIdentifier("gemini-connection-details")
    }
}

struct GeminiAccountRow: View {
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var theme: ThemeStore

    var body: some View {
        let tokens = theme.current.tokens
        HStack(spacing: 12) {
            ProviderBrandIcon(provider: .gemini, size: 36)
            VStack(alignment: .leading, spacing: 2) {
                Text("Gemini").font(.system(size: 13, weight: .semibold))
                    .foregroundStyle(tokens.textPrimary)
                if let usage = vm.geminiUsage {
                    TextPlanBadge(displayName: usage.planDisplayName,
                                  compactName: usage.planDisplayName.uppercased(), theme: theme.current)
                        .scaleEffect(0.85)
                        .frame(maxWidth: .infinity, alignment: .leading)
                } else {
                    Text("gemini_web_subscription".l)
                        .font(.system(size: 11)).foregroundStyle(tokens.textTertiary)
                }
            }
            Spacer(minLength: 4)
            Button { GeminiConnectionWindow.shared.present(vm: vm) } label: {
                Image(systemName: "link")
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(tokens.textTertiary)
                    .padding(7)
                    .background(tokens.divider)
                    .clipShape(RoundedRectangle(cornerRadius: 8))
            }.buttonStyle(.plain).help("gemini_connect".l)
        }
        .padding(12)
        .background(theme.current.tokens.bgSecondary)
        .clipShape(RoundedRectangle(cornerRadius: 12))
    }
}

@MainActor
final class GeminiConnectionWindow: NSObject, NSWindowDelegate {
    static let shared = GeminiConnectionWindow()
    private var window: NSWindow?

    func present(vm: UsageViewModel) {
        if let window { window.makeKeyAndOrderFront(nil); NSApp.activate(ignoringOtherApps: true); return }
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 470, height: 560),
                              styleMask: [.titled, .closable], backing: .buffered, defer: false)
        window.title = "gemini_connect".l
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.contentView = NSHostingView(rootView: GeminiConnectionView(source: vm.geminiRecoverySource).environmentObject(vm))
        self.window = window
        window.center()
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    func windowWillClose(_ notification: Notification) {
        window?.contentView = nil
        window = nil
    }
}

struct GeminiConnectionView: View {
    @EnvironmentObject var vm: UsageViewModel
    @StateObject private var connection: BrowserConnectionModel

    init(source: GeminiRecoverySource? = nil) {
        _connection = StateObject(wrappedValue: BrowserConnectionModel(preferredSource: source))
    }

    var body: some View {
        BrowserConnectionForm(provider: .gemini, model: connection, onConnect: { cookie, account, recoverySource in
            try await vm.connectGemini(cookie: cookie, accountIndex: account, recoverySource: recoverySource)
        }, onDisconnect: {
            connection.message = vm.disconnectGemini() ? nil : "gemini_keychain_remove_error".l
        }, recoverySource: vm.geminiRecoverySource, recoveryAttempt: vm.geminiRecoveryAttempt,
           refreshFailure: vm.geminiRefreshFailure, onDisableRecovery: {
            vm.disableGeminiRecovery()
            connection.message = "gemini_reconnect_disabled".l
        })
    }
}
