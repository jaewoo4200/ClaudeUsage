import SwiftUI

struct BrowserSessionLoginView: View {
    let onCookies: (String) -> Void
    let onCancel: () -> Void
    @StateObject private var connection = BrowserConnectionModel()

    var body: some View {
        BrowserConnectionForm(provider: .claude, model: connection, onConnect: { cookie, _, _ in
            _ = try await UsageService.fetchSnapshot(cookie: cookie)
            try Task.checkCancellation()
            onCookies(cookie)
        }, onCancel: onCancel)
    }
}
