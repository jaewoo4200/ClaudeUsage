import SwiftUI

struct TodayTokensButton<Label: View>: View {
    @ViewBuilder let label: () -> Label
    @State private var showsDetails = false

    var body: some View {
        Button { showsDetails.toggle() } label: { label() }
            .buttonStyle(.plain)
            .help("today_tokens_details".l)
            .accessibilityIdentifier("today-token-details-button")
            .popover(isPresented: $showsDetails, arrowEdge: .bottom) {
                TodayTokensView()
            }
    }
}

struct TodayTokensView: View {
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var language: LanguageStore

    var body: some View {
        let summary = vm.todayTokenSummary(localCollectionEnabled: settings.usageHistoryEnabled)
        let tokens = theme.current.tokens
        ScrollView {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .firstTextBaseline) {
                Text("widget_today_tokens".l).font(.system(size: 14, weight: .bold))
                Spacer(minLength: 8)
                Text(summary.total.map { $0.formatted(.number) } ?? summary.displayTotal)
                    .font(.system(size: 13, weight: .semibold))
                    .monospacedDigit()
                    .fixedSize()
            }
            Divider()
            if summary.claude != .hidden {
                providerRow("Claude", source: "today_tokens_claude_source".l, state: summary.claude)
            }
            if summary.codex != .hidden {
                providerRow("Codex", source: "today_tokens_codex_source".l, state: summary.codex)
            }
            if settings.showGemini {
                providerRow("Gemini", source: "gemini_tokens_not_reported".l, state: .unavailable)
            }

            if summary.codex == .pending {
                Text("today_tokens_codex_pending".l)
                    .font(.system(size: 11))
                    .foregroundStyle(tokens.textSecondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
            if summary.codex.count == nil, let bucket = summary.latestCodexBucket {
                Divider()
                VStack(alignment: .leading, spacing: 4) {
                    Text("today_tokens_last_report".l + " · " + bucket.startDate)
                        .font(.system(size: 10))
                        .foregroundStyle(tokens.textTertiary)
                    Text(bucket.tokens.formatted(.number) + " " + "today_tokens_unit".l)
                        .font(.system(size: 12, weight: .semibold))
                        .monospacedDigit()
                }
            }
            Divider()
            TodayTokenCostSection()
        }
        .foregroundStyle(tokens.textPrimary)
        .padding(16)
        }
        .frame(width: 310, height: 520)
        .background(tokens.bg)
    }

    private func providerRow(_ title: String, source: String, state: TodayTokenState) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(alignment: .firstTextBaseline) {
                Text(title).fontWeight(.semibold)
                Spacer(minLength: 8)
                Text(state.displayValue)
                    .monospacedDigit()
                    .fixedSize()
            }
            .font(.system(size: 12))
            Text(source)
                .font(.system(size: 10))
                .foregroundStyle(theme.current.tokens.textTertiary)
                .fixedSize(horizontal: false, vertical: true)
        }
        .accessibilityElement(children: .combine)
    }
}

struct TodayTokenCostSection: View {
    var includesClaude = true
    var includesCodex = true
    @EnvironmentObject var vm: UsageViewModel
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var theme: ThemeStore
    @EnvironmentObject var language: LanguageStore

    var body: some View {
        let now = Date()
        let enabled = settings.usageHistoryEnabled
        let showsClaude = includesClaude && settings.showClaude
        let showsCodex = includesCodex && settings.showCodex
        let claude = enabled && showsClaude ? vm.claudeLocalTokenUsage?.estimatedCost?.current(on: now) : nil
        let codex = enabled && showsCodex ? vm.codexLocalCost?.current(on: now) : nil
        let amounts = [claude?.availableUSD, codex?.availableUSD].compactMap { $0 }
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .firstTextBaseline) {
                Text("today_cost_title".l).font(.system(size: 13, weight: .semibold))
                    .fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: 8)
                Text(TokenCostEstimate.display(amounts.isEmpty ? nil : amounts.reduce(0, +)))
                    .font(.system(size: 12, weight: .semibold)).monospacedDigit().fixedSize()
            }
            if showsCodex { costRow("Codex", estimate: codex) }
            if showsClaude { costRow("Claude Code", estimate: claude) }
            Text(enabled ? "today_cost_coverage".l : "today_cost_disabled".l)
                .font(.system(size: 10)).foregroundStyle(theme.current.tokens.textSecondary)
                .fixedSize(horizontal: false, vertical: true)
            Text("today_cost_explanation".l)
                .font(.system(size: 10)).foregroundStyle(theme.current.tokens.textTertiary)
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 12) {
                Link("OpenAI", destination: TokenCostPricing.openAIURL)
                Link("Anthropic", destination: TokenCostPricing.anthropicURL)
            }.font(.system(size: 10))
            Text(String(format: "today_cost_price_date".l, TokenCostPricing.checkedAt))
                .font(.system(size: 9)).foregroundStyle(theme.current.tokens.textTertiary)
        }
        .accessibilityIdentifier("today-token-cost-section")
    }

    private func costRow(_ title: String, estimate: TokenCostEstimate?) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            HStack {
                Text(title)
                Spacer(minLength: 8)
                Text(TokenCostEstimate.display(estimate?.availableUSD)).monospacedDigit().fixedSize()
            }.font(.system(size: 11))
            if let estimate, estimate.unpricedRecords > 0 || estimate.incompleteScan {
                Text(String(format: "today_cost_partial".l, estimate.pricedRecords, estimate.unpricedRecords))
                    .font(.system(size: 9)).foregroundStyle(theme.current.tokens.textTertiary)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }
}

extension TodayTokenSummary {
    @MainActor
    var displayTotal: String {
        if let total { return TokenCountFormatter.compact(total) }
        if let reportedTotal, reportedTotal > 0 {
            return String(format: "today_tokens_partial".l, TokenCountFormatter.compact(reportedTotal))
        }
        if claude == .pending || codex == .pending { return "today_tokens_pending".l }
        if let reportedTotal {
            return String(format: "today_tokens_partial".l, TokenCountFormatter.compact(reportedTotal))
        }
        return "today_tokens_unavailable".l
    }
}

extension TodayTokenState {
    @MainActor
    var displayValue: String {
        switch self {
        case .available(let value): return value.formatted(.number)
        case .pending: return "today_tokens_pending".l
        case .disabled: return "today_tokens_disabled".l
        case .unavailable: return "today_tokens_unavailable".l
        case .hidden: return "provider_hidden".l
        }
    }
}
