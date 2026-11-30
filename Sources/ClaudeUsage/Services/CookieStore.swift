import Foundation
import Security
import LocalAuthentication

enum CookieStore {
    private static let service = "app.claudeusage"

    @discardableResult
    static func save(_ cookieString: String, account: String = "claude.ai-cookie", allowInteraction: Bool = true) -> Bool {
        guard let data = cookieString.data(using: .utf8) else { return false }
        var query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account
        ]
        if !allowInteraction {
            let context = LAContext()
            context.interactionNotAllowed = true
            query[kSecUseAuthenticationContext as String] = context
        }
        let status = SecItemUpdate(query as CFDictionary, [kSecValueData as String: data] as CFDictionary)
        if status == errSecSuccess { return true }
        guard status == errSecItemNotFound else { return false }
        var attributes = query
        attributes[kSecValueData as String] = data
        // 이 기기에서만 접근, 첫 unlock 후에만 접근 가능 — iCloud 백업/다른 기기 복원 방지
        attributes[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        return SecItemAdd(attributes as CFDictionary, nil) == errSecSuccess
    }

    static func load(account: String = "claude.ai-cookie") -> String? {
        try? loadChecked(account: account, allowInteraction: true)
    }

    enum ReadError: Error { case unavailable, invalidData }

    static func loadChecked(account: String, allowInteraction: Bool) throws -> String? {
        var query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        if !allowInteraction {
            let context = LAContext()
            context.interactionNotAllowed = true
            query[kSecUseAuthenticationContext as String] = context
        }
        var item: AnyObject?
        let status = SecItemCopyMatching(query as CFDictionary, &item)
        if status == errSecItemNotFound { return nil }
        guard status == errSecSuccess else { throw ReadError.unavailable }
        guard let data = item as? Data, let value = String(data: data, encoding: .utf8) else {
            throw ReadError.invalidData
        }
        return value
    }

    @discardableResult
    static func clear(account: String = "claude.ai-cookie") -> Bool {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: account
        ]
        let status = SecItemDelete(query as CFDictionary)
        return status == errSecSuccess || status == errSecItemNotFound
    }
}

enum WidgetPositionStore {
    private static let key = "widget.position"

    static func save(_ point: NSPoint, id: String = "combined") {
        let dict = ["x": point.x, "y": point.y]
        UserDefaults.standard.set(dict, forKey: storageKey(for: id))
    }

    static func load(id: String = "combined") -> NSPoint? {
        guard let dict = UserDefaults.standard.dictionary(forKey: storageKey(for: id)),
              let x = dict["x"] as? Double,
              let y = dict["y"] as? Double else { return nil }
        return NSPoint(x: x, y: y)
    }

    private static func storageKey(for id: String) -> String {
        id == "combined" ? key : "\(key).\(id)"
    }
}
