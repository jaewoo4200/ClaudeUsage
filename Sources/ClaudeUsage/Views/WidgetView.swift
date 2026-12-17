import SwiftUI
import AppKit

enum WidgetProvider: String, CaseIterable, Identifiable {
    case claude
    case openAI = "openai"
    case gemini

    var id: String { rawValue }

    @MainActor
    var displayName: String {
        switch self {
        case .claude: return "claude_short".l
        case .openAI: return "openai_short".l
        case .gemini: return "Gemini"
        }
    }

    var brand: ProviderBrand {
        switch self {
        case .claude: return .claude
        case .openAI: return .codex
        case .gemini: return .gemini
        }
    }
}

enum WidgetPanelKind: String, CaseIterable, Hashable {
    case combined
    case claude
    case openAI = "openai"
    case gemini

    var provider: WidgetProvider? {
        switch self {
        case .combined: return nil
        case .claude: return .claude
        case .openAI: return .openAI
        case .gemini: return .gemini
        }
    }
}

struct WidgetView: View {
    let panelID: String
    let provider: WidgetProvider?
    var onHide: () -> Void

    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var language: LanguageStore
    @EnvironmentObject var settings: AppSettings
    @StateObject private var breakdownPresentation: WidgetBreakdownPresentation

    @MainActor init(
        panelID: String = WidgetPanelKind.combined.rawValue,
        provider: WidgetProvider? = nil,
        breakdownPresentation: WidgetBreakdownPresentation? = nil,
        onHide: @escaping () -> Void = {}
    ) {
        self.panelID = panelID
        self.provider = provider
        self.onHide = onHide
        _breakdownPresentation = StateObject(wrappedValue: breakdownPresentation ?? WidgetBreakdownPresentation())
    }

    var body: some View {
        layout
            .environment(\.hideWidget, onHide)
            .environmentObject(breakdownPresentation)
            .contentShape(Rectangle())
            .background(WidgetHoverRegion { breakdownPresentation.isWidgetHovered = $0 })
            .task(id: breakdownPresentation.isWidgetHovered) {
                guard !breakdownPresentation.isWidgetHovered else { return }
                // Keep the detail open while crossing columns or while AppKit resizes the panel.
                try? await Task.sleep(nanoseconds: 250_000_000)
                guard !Task.isCancelled else { return }
                breakdownPresentation.dismissAfterExit()
            }
            .onChange(of: settings.widgetLayoutMode) { _ in breakdownPresentation.resetForLayoutChange() }
            .onChange(of: theme.current) { _ in breakdownPresentation.resetForLayoutChange() }
            .background(
                GeometryReader { proxy in
                    Color.clear.preference(key: WidgetContentSizeKey.self, value: proxy.size)
                }
            )
            .onPreferenceChange(WidgetContentSizeKey.self) { size in
                guard size.width > 0, size.height > 0 else { return }
                NotificationCenter.default.post(
                    name: .widgetContentSizeDidChange,
                    object: nil,
                    userInfo: ["size": size, "panelID": panelID]
                )
            }
            .modifier(WidgetWindowDrag())
            .modifier(UsageSurfaceActivity())
    }

    @ViewBuilder
    private var layout: some View {
        if let provider {
            SingleProviderWidget(provider: provider)
        } else if let only = settings.onlyVisibleProvider {
            // 서비스를 하나만 켜면 배치와 상관없이 그 서비스 한 장
            SingleProviderWidget(provider: only)
        } else {
            switch settings.widgetLayoutMode {
            case .stacked, .separate:
                StackedWidget()
            case .horizontal:
                HorizontalWidget()
            case .paged:
                PagedWidget()
            }
        }
    }
}

/// SwiftUI decides which non-button presses become drags; AppKit owns the actual window movement.
private struct WidgetWindowDrag: ViewModifier {
    func body(content: Content) -> some View {
        content.gesture(
            DragGesture(minimumDistance: 3)
                .onChanged { _ in
                    (NSApp.currentEvent?.window as? FloatingPanel)?.beginWidgetDrag()
                }
        )
    }
}

private struct HideWidgetKey: EnvironmentKey {
    static let defaultValue: () -> Void = {}
}

extension EnvironmentValues {
    var hideWidget: () -> Void {
        get { self[HideWidgetKey.self] }
        set { self[HideWidgetKey.self] = newValue }
    }
}

struct WidgetHideButton: View {
    @Environment(\.hideWidget) private var hideWidget
    @EnvironmentObject private var theme: ThemeStore
    @State private var isHovered = false

    var body: some View {
        WidgetHideControl(color: NSColor(theme.current.tokens.textSecondary), action: hideWidget)
            .frame(width: 22, height: 22)
            .background(theme.current.tokens.bgSecondary.opacity(isHovered ? 1 : 0),
                        in: RoundedRectangle(cornerRadius: 5))
            .background(WidgetHoverRegion { isHovered = $0 })
    }
}

/// A native control owns its mouse-down tracking, separate from the surrounding window drag gesture.
private struct WidgetHideControl: NSViewRepresentable {
    let color: NSColor
    let action: () -> Void

    func makeCoordinator() -> Coordinator { Coordinator() }

    func makeNSView(context: Context) -> NSButton {
        let image = NSImage(systemSymbolName: "minus", accessibilityDescription: nil)!
            .withSymbolConfiguration(.init(pointSize: 10, weight: .semibold))!
        let button = NSButton(image: image, target: context.coordinator, action: #selector(Coordinator.hide))
        button.isBordered = false
        button.imageScaling = .scaleNone
        button.focusRingType = .none
        button.identifier = NSUserInterfaceItemIdentifier("widget-hide")
        button.setAccessibilityIdentifier("widget-hide")
        return button
    }

    func updateNSView(_ button: NSButton, context: Context) {
        context.coordinator.action = action
        button.contentTintColor = color
        button.toolTip = "widget_hide_this".l
        button.setAccessibilityLabel("widget_hide_this".l)
    }

    final class Coordinator: NSObject {
        var action: (() -> Void)?
        @objc func hide() { action?() }
    }
}

extension Notification.Name {
    static let widgetContentSizeDidChange = Notification.Name("widgetContentSizeDidChange")
}

private struct WidgetContentSizeKey: PreferenceKey {
    static var defaultValue: CGSize = .zero

    static func reduce(value: inout CGSize, nextValue: () -> CGSize) {
        value = nextValue()
    }
}

// MARK: - Layouts

private struct StackedWidget: View {
    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var settings: AppSettings

    var body: some View {
        let tokens = theme.current.tokens
        VStack(alignment: .leading, spacing: 8) {
            ForEach(settings.visibleProviders) { provider in
                if provider != settings.visibleProviders.first { Divider().background(tokens.divider) }
                ProviderWidgetSection(provider: provider, showsHideButton: provider == settings.visibleProviders.first)
            }
            if settings.usagePetEnabled {
                Divider().background(tokens.divider)
                WidgetMimoCompanion()
            }
        }
        .padding(18)
        .frame(width: 240)
        .widgetPanelSurface(theme.current)
    }
}

private struct HorizontalWidget: View {
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var settings: AppSettings

    var body: some View {
        let tokens = theme.current.tokens
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .top, spacing: 12) {
                ForEach(settings.visibleProviders) { provider in
                    if provider != settings.visibleProviders.first { Divider().background(tokens.divider) }
                    VStack(alignment: .leading, spacing: 8) {
                        ProviderWidgetSection(provider: provider, contentWidth: WidgetGaugeWidth.horizontalColumn,
                                              showsBreakdown: false, showsHideButton: provider == settings.visibleProviders.last)
                        if settings.showClaude, provider == settings.visibleProviders.first(where: { $0 != .claude }),
                           let breakdown = vm.claudeWeeklyBreakdown {
                            Divider().background(tokens.divider)
                            WidgetBreakdownView(breakdown: breakdown)
                        }
                    }
                    .frame(maxWidth: .infinity, alignment: .topLeading)
                }
            }
            .fixedSize(horizontal: false, vertical: true)

            Divider().background(tokens.divider)

            HStack(alignment: .center, spacing: 12) {
                if settings.usagePetEnabled {
                    WidgetMimoCompanion(wide: true)
                        .frame(maxWidth: .infinity, alignment: .leading)
                    Divider().background(tokens.divider)
                }
                HorizontalUsageBrief(twoColumns: !settings.usagePetEnabled)
                    .frame(maxWidth: .infinity, alignment: .topLeading)
            }
            .fixedSize(horizontal: false, vertical: true)
        }
        .padding(16)
        .frame(width: 480 + CGFloat(max(0, settings.visibleProviders.count - 2)) * 236)
        .widgetPanelSurface(theme.current)
    }
}

private struct HorizontalUsageBrief: View {
    var twoColumns = false
    private struct ResetCandidate {
        let provider: WidgetProvider
        let metric: UsageDisplayMetric
    }

    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var history: UsageHistoryStore
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var theme: ThemeStore

    var body: some View {
        let tokens = theme.current.tokens
        let snapshot = vm.historySnapshot(includingSpark: settings.showOpenAISparkLimits)
        let trend = settings.usageHistoryEnabled
            ? history.trend(showClaude: settings.showClaude, showCodex: settings.showCodex, showGemini: settings.showGemini) : .empty

        let columns = Array(repeating: GridItem(.flexible(), alignment: .leading), count: twoColumns ? 2 : 1)
        LazyVGrid(columns: columns, alignment: .leading, spacing: 4) {
            insightRow(
                systemName: "gauge",
                title: "widget_headroom".l,
                color: tokens.color(forLevel: UsageLevel.from(snapshot.pressure ?? 0))
            ) {
                Text(headroomText(snapshot: snapshot))
            }

            insightRow(
                systemName: "clock.arrow.circlepath",
                title: "widget_next_reset".l,
                color: tokens.warn
            ) {
                nextResetValue
            }

            if settings.showCodex, let resetCredits = vm.openAIUsage?.rateLimitResetCredits {
                insightRow(
                    systemName: "ticket",
                    title: "widget_reset_credits".l,
                    color: tokens.accentSecondary
                ) {
                    Text(resetCreditText(resetCredits))
                }
            }

            insightRow(
                systemName: "chart.line.uptrend.xyaxis",
                title: "widget_recent_activity".l,
                color: tokens.ok
            ) {
                Text(recentActivityText(trend: trend))
            }

            TodayTokensButton {
                insightRow(
                    systemName: "sum",
                    title: "widget_today_tokens".l,
                    color: tokens.accentSecondary
                ) {
                    Text(vm.todayTokenSummary(localCollectionEnabled: settings.usageHistoryEnabled).displayTotal)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .top)
        .accessibilityElement(children: .contain)
    }

    private func insightRow<Value: View>(
        systemName: String,
        title: String,
        color: Color,
        @ViewBuilder value: () -> Value
    ) -> some View {
        let tokens = theme.current.tokens
        return HStack(spacing: 6) {
            Image(systemName: systemName)
                .font(.system(size: 10, weight: .bold))
                .foregroundStyle(color)
                .frame(width: 14, height: 14)
            Text(title)
                .font(.system(size: 9, weight: .medium))
                .foregroundStyle(tokens.textTertiary)
                .lineLimit(1)
            Spacer(minLength: 4)
            value()
                .font(.system(size: 10, weight: .bold))
                .foregroundStyle(tokens.textPrimary)
                .monospacedDigit()
                .lineLimit(1)
                .minimumScaleFactor(0.78)
        }
        .frame(height: 17)
    }

    @ViewBuilder
    private var nextResetValue: some View {
        if let candidate = nextResetCandidate(), let reset = candidate.metric.resetsAt {
            HStack(spacing: 4) {
                Text(candidate.provider.displayName)
                    .foregroundStyle(theme.current.tokens.textTertiary)
                CountdownText(resetsAt: reset, isWeekly: candidate.metric.isWeekly)
            }
        } else {
            Text("–")
        }
    }

    private func headroomText(snapshot: UsageHistorySnapshot) -> String {
        guard let pressure = snapshot.pressure else { return "–" }
        return "\(Int(max(0, 100 - pressure).rounded()))%"
    }

    private func nextResetCandidate(now: Date = Date()) -> ResetCandidate? {
        let claude = (settings.showClaude ? vm.claudeDisplayMetrics : []).map { ResetCandidate(provider: .claude, metric: $0) }
        let codex = (settings.showCodex ? vm.openAIDisplayMetrics(includingSpark: settings.showOpenAISparkLimits) : [])
            .map { ResetCandidate(provider: .openAI, metric: $0) }
        let gemini = (settings.showGemini ? vm.geminiDisplayMetrics : []).map { ResetCandidate(provider: .gemini, metric: $0) }
        return (claude + codex + gemini)
            .filter { ($0.metric.resetsAt ?? .distantPast) > now }
            .min { ($0.metric.resetsAt ?? .distantFuture) < ($1.metric.resetsAt ?? .distantFuture) }
    }

    private func recentActivityText(trend: UsageTrend) -> String {
        guard settings.usageHistoryEnabled else { return "widget_history_off".l }
        if trend.resetDetected { return "widget_reset_detected".l }
        if let tokens = trend.recentTokenDelta, tokens > 0 {
            return String(format: "widget_recent_tokens_value".l, TokenCountFormatter.compact(tokens))
        }
        if let rate = trend.percentPerHour, rate > 0.05 {
            return String(format: "+%.1f%%p", rate)
        }
        if trend.points.count > 1 { return "widget_no_recent_change".l }
        return "widget_collecting_history".l
    }

    private func resetCreditText(_ resetCredits: OpenAIRateLimitResetCredits, now: Date = Date()) -> String {
        let count = resetCredits.usableCount(at: now)
        guard count > 0 else { return "widget_reset_credits_none".l }
        guard let expiry = resetCredits.earliestExpiry(at: now) else {
            return String(format: "widget_reset_credits_count".l, count)
        }
        let components = Calendar.current.dateComponents([.month, .day], from: expiry)
        return String(
            format: "widget_reset_credits_expiry".l,
            count,
            components.month ?? 0,
            components.day ?? 0
        )
    }
}

private struct PagedWidget: View {
    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var settings: AppSettings
    @State private var selectedProvider: WidgetProvider = .claude

    private var activeProvider: WidgetProvider {
        settings.visibleProviders.contains(selectedProvider) ? selectedProvider : settings.visibleProviders[0]
    }

    var body: some View {
        let tokens = theme.current.tokens
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                pageButton(systemName: "chevron.left", helpKey: "widget_previous_provider")
                Spacer()
                HStack(spacing: 6) {
                    ForEach(settings.visibleProviders) { provider in
                        Circle()
                            .fill(provider == activeProvider ? tokens.accent : tokens.bgRing)
                            .frame(width: 6, height: 6)
                    }
                    Text(activeProvider.displayName)
                        .font(.system(size: 10, weight: .bold))
                        .foregroundStyle(tokens.textTertiary)
                }
                Spacer()
                pageButton(systemName: "chevron.right", helpKey: "widget_next_provider")
                WidgetHideButton()
            }

            ProviderWidgetSection(provider: activeProvider)
                .id(activeProvider.rawValue)
                .transition(.opacity.combined(with: .move(edge: .trailing)))
                .accessibilityIdentifier("widget-page-\(activeProvider.rawValue)")

            if settings.usagePetEnabled {
                Divider().background(tokens.divider)
                WidgetMimoCompanion()
            }
        }
        .padding(18)
        .frame(width: 240)
        .widgetPanelSurface(theme.current)
    }

    private func pageButton(systemName: String, helpKey: String) -> some View {
        Button {
            withAnimation(.easeInOut(duration: 0.18)) {
                let providers = settings.visibleProviders
                let index = providers.firstIndex(of: activeProvider) ?? 0
                let step = systemName == "chevron.left" ? -1 : 1
                selectedProvider = providers[(index + step + providers.count) % providers.count]
            }
        } label: {
            Image(systemName: systemName)
                .font(.system(size: 10, weight: .heavy))
                .foregroundStyle(theme.current.tokens.textSecondary)
                .frame(width: 24, height: 24)
                .background(theme.current.tokens.bgSecondary)
                .clipShape(Circle())
        }
        .buttonStyle(.plain)
        .help(helpKey.l)
    }
}

private struct SingleProviderWidget: View {
    let provider: WidgetProvider

    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var settings: AppSettings

    var body: some View {
        let tokens = theme.current.tokens
        VStack(alignment: .leading, spacing: 8) {
            ProviderWidgetSection(provider: provider, showsHideButton: true)
            if settings.usagePetEnabled {
                Divider().background(tokens.divider)
                WidgetMimoCompanion()
            }
        }
        .padding(18)
        .frame(width: 240)
        .widgetPanelSurface(theme.current)
    }
}

// MARK: - Provider content

private struct ProviderWidgetSection: View {
    let provider: WidgetProvider
    /// 줄이 차지하는 폭. 세로·전환·분리 위젯은 240 − 여백 18×2
    var contentWidth: CGFloat = WidgetGaugeWidth.narrow
    var showsBreakdown = true
    var showsHideButton = false

    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var breakdownPresentation: WidgetBreakdownPresentation

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 6) {
                providerHeader
                if showsHideButton { WidgetHideButton() }
            }
            if provider == .claude {
                if vm.snapshot != nil {
                    metricRows(vm.claudeDisplayMetrics, breakdown: vm.claudeWeeklyBreakdown)
                    if showsBreakdown, let breakdown = vm.claudeWeeklyBreakdown {
                        Divider().background(theme.current.tokens.divider)
                        WidgetBreakdownView(breakdown: breakdown)
                    }
                } else {
                    EmptyStateInline()
                }
            } else if provider == .gemini {
                if vm.geminiUsage != nil {
                    metricRows(vm.geminiDisplayMetrics)
                } else {
                    Text(vm.geminiStatusText)
                        .font(.system(size: 11))
                        .foregroundStyle(theme.current.tokens.textSecondary)
                        .frame(maxWidth: .infinity, minHeight: 40, maxHeight: 40, alignment: .leading)
                }
            } else if vm.openAIState.isLoaded, !openAIMetrics.isEmpty {
                metricRows(openAIMetrics)
            } else {
                OpenAIEmptyStateInline()
            }
        }
        .frame(maxWidth: .infinity, alignment: .topLeading)
    }

    private var openAIMetrics: [UsageDisplayMetric] {
        vm.openAIDisplayMetrics(includingSpark: settings.showOpenAISparkLimits)
    }

    private func metricRows(_ metrics: [UsageDisplayMetric], breakdown: UsageBreakdown? = nil) -> some View {
        GaugeMetricList(
            metrics: metrics,
            breakdown: breakdown,
            theme: theme.current,
            style: .widget(width: contentWidth),
            widgetBreakdownOpen: breakdownPresentation.isOpen(pinned: settings.widgetBreakdownPinned),
            onWidgetBreakdownHover: { breakdownPresentation.reveal() },
            onWidgetBreakdownToggle: {
                if breakdownPresentation.isOpen(pinned: settings.widgetBreakdownPinned) {
                    settings.widgetBreakdownPinned = false
                    breakdownPresentation.dismiss()
                } else {
                    breakdownPresentation.show()
                }
            }
        )
    }

    @ViewBuilder
    private var providerHeader: some View {
        if theme.current.isLegacy {
            LegacyProviderHeader(provider: provider.brand,
                                 plan: providerPlan, status: "", theme: theme.current, compact: true,
                                 statusAccessory: geminiStatusAccessory)
        } else {
            GaugeProviderHeader(
                name: provider.displayName,
                nameColor: provider.brand.nameColor,
                plan: providerPlan,
                isLoaded: providerIsLoaded,
                status: provider == .gemini ? vm.geminiStatusText : "",
                tokens: theme.current.tokens,
                compact: true,
                statusAccessory: geminiStatusAccessory
            ) {
                providerIcon(size: 18)
            }
        }
    }

    private var geminiStatusAccessory: AnyView? {
        provider == .gemini ? AnyView(GeminiWidgetStatusButton()) : nil
    }

    private var providerIsLoaded: Bool {
        switch provider {
        case .claude: return vm.snapshot != nil
        case .openAI: return vm.openAIState.isLoaded
        case .gemini: return vm.geminiState.isLoaded
        }
    }

    private var providerPlan: String? {
        if provider == .gemini { return vm.geminiUsage?.planDisplayName }
        guard providerIsLoaded else { return nil }
        switch provider {
        case .claude: return vm.plan.displayName
        case .openAI: return vm.openAIPlanDisplayName
        case .gemini: return vm.geminiUsage?.planDisplayName
        }
    }

    @ViewBuilder
    private func providerIcon(size: CGFloat) -> some View {
        switch provider {
        case .claude:
            ClaudeProviderIcon(size: size)
        case .openAI:
            CodexProviderIcon(size: size)
        case .gemini:
            ProviderBrandIcon(provider: .gemini, size: size)
        }
    }
}

/// 위젯 줄 폭 (WidgetView 레이아웃 치수에서 계산)
enum WidgetGaugeWidth {
    /// 세로·전환·분리: 240 − 여백 18×2
    static let narrow: CGFloat = 204
    /// 가로: (480 − 여백 16×2 − 간격 12×2 − 구분선 1) ÷ 2
    static let horizontalColumn: CGFloat = 211
}

// MARK: - Common

extension View {
    /// 위젯 판을 깐다. 빛 번짐(헤일로·오라)이 둥근 모서리 밖 투명한 창 영역으로 새지 않도록 내용을 판 모양으로 자른다.
    func widgetPanelSurface(_ theme: ThemeKind) -> some View {
        let shape = RoundedRectangle(cornerRadius: theme.tokens.cornerOuter, style: .continuous)
        return clipShape(shape).background(WidgetPanelSurface(theme: theme))
    }
}

private struct WidgetPanelSurface: View {
    let theme: ThemeKind

    var body: some View {
        let tokens = theme.tokens
        let shape = RoundedRectangle(cornerRadius: tokens.cornerOuter, style: .continuous)
        Group {
            if theme == .hybrid || theme == .aura {
                shape.fill(
                    LinearGradient(
                        colors: [tokens.bg, tokens.bgSecondary],
                        startPoint: .top,
                        endPoint: .bottom
                    )
                )
            } else {
                shape.fill(tokens.bg)
            }
        }
        .overlay(shape.stroke(tokens.border, lineWidth: 1))
    }
}

private struct EmptyStateInline: View {
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var theme: ThemeStore

    var body: some View {
        let tokens = theme.current.tokens
        switch vm.state {
        case .loading:
            ProgressView().controlSize(.small).padding(.vertical, 12)
        case .needsLogin:
            Text("login_required".l)
                .font(.system(size: 11))
                .foregroundStyle(tokens.textTertiary)
                .padding(.vertical, 12)
        case .error:
            Text("load_failed".l)
                .font(.system(size: 11))
                .foregroundStyle(tokens.warn)
                .padding(.vertical, 12)
        case .loaded:
            EmptyView()
        }
    }
}

private struct OpenAIEmptyStateInline: View {
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var theme: ThemeStore

    var body: some View {
        let tokens = theme.current.tokens
        switch vm.openAIState {
        case .loading:
            ProgressView().controlSize(.small).padding(.vertical, 12)
        case .unavailable:
            Text("openai_not_connected".l)
                .font(.system(size: 11))
                .foregroundStyle(tokens.textTertiary)
                .multilineTextAlignment(.leading)
                .padding(.vertical, 12)
        case .error:
            Text("load_failed".l)
                .font(.system(size: 11))
                .foregroundStyle(tokens.warn)
                .padding(.vertical, 12)
        case .loaded:
            Text("usage_unavailable".l)
                .font(.system(size: 11))
                .foregroundStyle(tokens.textTertiary)
                .padding(.vertical, 12)
        }
    }
}
