import AppKit
import SwiftUI

private struct UsageSurfaceActiveKey: EnvironmentKey {
    static let defaultValue = true
}

extension EnvironmentValues {
    var usageSurfaceActive: Bool {
        get { self[UsageSurfaceActiveKey.self] }
        set { self[UsageSurfaceActiveKey.self] = newValue }
    }
}

struct UsageSurfaceActivity: ViewModifier {
    @State private var active = false

    func body(content: Content) -> some View {
        content
            .environment(\.usageSurfaceActive, active)
            .background(UsageSurfaceObserver { active = $0 }.allowsHitTesting(false))
    }
}

private struct UsageSurfaceObserver: NSViewRepresentable {
    let onChange: (Bool) -> Void

    func makeNSView(context: Context) -> UsageSurfaceObserverView {
        let view = UsageSurfaceObserverView()
        view.onChange = onChange
        return view
    }

    func updateNSView(_ view: UsageSurfaceObserverView, context: Context) { view.onChange = onChange }
    static func dismantleNSView(_ view: UsageSurfaceObserverView, coordinator: ()) { view.invalidate() }
}

/// MenuBarExtra can retain a hidden window. Appearance callbacks alone do not cover that case.
@MainActor
final class UsageSurfaceObserverView: NSView {
    var onChange: ((Bool) -> Void)?
    private(set) var active = false
    private var updateScheduled = false
    private var visibilityObservation: NSKeyValueObservation?

    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        NotificationCenter.default.removeObserver(self)
        visibilityObservation = nil
        if let window {
            visibilityObservation = window.observe(\.isVisible, options: [.new]) { [weak self] _, _ in
                Task { @MainActor [weak self] in self?.scheduleUpdate() }
            }
            for name in [NSWindow.didChangeOcclusionStateNotification, NSWindow.didMiniaturizeNotification,
                         NSWindow.didDeminiaturizeNotification, NSWindow.didExposeNotification,
                         NSWindow.willCloseNotification] {
                NotificationCenter.default.addObserver(self, selector: #selector(scheduleUpdate), name: name, object: window)
            }
        }
        scheduleUpdate()
    }

    override func viewDidHide() { super.viewDidHide(); scheduleUpdate() }
    override func viewDidUnhide() { super.viewDidUnhide(); scheduleUpdate() }

    @objc private func scheduleUpdate() {
        guard !updateScheduled else { return }
        updateScheduled = true
        // Publish after AppKit has finished ordering the window and SwiftUI has finished its update.
        DispatchQueue.main.async { [weak self] in
            guard let self else { return }
            self.updateScheduled = false
            let visible = self.window.map {
                $0.isVisible && !$0.isMiniaturized && $0.occlusionState.contains(.visible)
            } ?? false
            let value = visible && !self.isHiddenOrHasHiddenAncestor
            guard value != self.active else { return }
            self.active = value
            self.onChange?(value)
        }
    }

    func invalidate() {
        NotificationCenter.default.removeObserver(self)
        visibilityObservation = nil
        onChange = nil
    }

    deinit { NotificationCenter.default.removeObserver(self) }
}
