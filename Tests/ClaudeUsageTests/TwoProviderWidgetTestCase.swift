import XCTest
@testable import ClaudeUsage

/// Legacy layout fixtures explicitly exercise Claude + Codex, regardless of the user's Gemini preference.
class TwoProviderWidgetTestCase: XCTestCase {
    private var savedVisibility: (Bool, Bool, Bool)?

    override func setUp() async throws {
        try await super.setUp()
        await MainActor.run {
            let settings = AppSettings.shared
            savedVisibility = (settings.showClaude, settings.showCodex, settings.showGemini)
            settings.showClaude = true
            settings.showCodex = true
            settings.showGemini = false
        }
    }

    override func tearDown() async throws {
        await MainActor.run {
            guard let savedVisibility else { return }
            let settings = AppSettings.shared
            settings.showClaude = true
            settings.showCodex = savedVisibility.1
            settings.showGemini = savedVisibility.2
            settings.showClaude = savedVisibility.0
        }
        try await super.tearDown()
    }
}
