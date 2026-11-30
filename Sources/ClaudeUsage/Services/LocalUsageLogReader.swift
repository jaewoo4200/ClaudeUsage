import Foundation

enum LocalUsageLogReader {
    static func number(_ value: Any?) -> Int64? {
        let parsed: Int64?
        if let number = value as? NSNumber {
            guard CFGetTypeID(number) != CFBooleanGetTypeID() else { return nil }
            parsed = Int64(number.stringValue)
        } else if let string = value as? String { parsed = Int64(string) }
        else { parsed = nil }
        return parsed.flatMap { $0 >= 0 ? $0 : nil }
    }

    // Bound memory even when a rollout contains a very large attachment or tool result.
    @discardableResult
    static func forEachLine(in url: URL, body: (Data) -> Void) -> Bool {
        guard let handle = try? FileHandle(forReadingFrom: url) else { return false }
        defer { try? handle.close() }
        let limit = 4 * 1_024 * 1_024
        var buffer = Data()
        var dropping = false
        var complete = true
        do {
            while let chunk = try handle.read(upToCount: 64 * 1_024), !chunk.isEmpty {
                if Task.isCancelled { return false }
                var start = chunk.startIndex
                while start < chunk.endIndex {
                    let end = chunk[start...].firstIndex(of: 0x0A) ?? chunk.endIndex
                    if !dropping {
                        if buffer.count + end - start <= limit { buffer.append(chunk[start..<end]) }
                        else { buffer.removeAll(keepingCapacity: true); dropping = true; complete = false }
                    }
                    if end < chunk.endIndex {
                        // Foundation JSON/date parsing can retain autoreleased objects until
                        // this background task ends; release each line's temporaries promptly.
                        if !dropping && !buffer.isEmpty { autoreleasepool { body(buffer) } }
                        buffer.removeAll(keepingCapacity: true); dropping = false
                        start = end + 1
                    } else { start = end }
                }
            }
            if !dropping && !buffer.isEmpty { autoreleasepool { body(buffer) } }
        } catch { return false }
        return complete
    }
}
