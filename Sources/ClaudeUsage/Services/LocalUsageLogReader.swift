import Foundation
import Darwin

/// Bounded, memory-only parsed metadata cache. Changed files are fully reparsed to preserve deduplication.
final class LocalUsageFileCache<Value> {
    struct Parsed {
        let value: Value
        let estimatedBytes: Int
        var complete = true
        var validUntil = Date.distantFuture
    }

    private struct Signature: Equatable {
        let device: Int32
        let inode: UInt64
        let size: Int64
        let modifiedSeconds: Int
        let modifiedNanos: Int
        let changedSeconds: Int
        let changedNanos: Int

        init?(_ url: URL) {
            var info = stat()
            guard lstat(url.path, &info) == 0, info.st_mode & S_IFMT == S_IFREG else { return nil }
            device = info.st_dev
            inode = info.st_ino
            size = info.st_size
            modifiedSeconds = info.st_mtimespec.tv_sec
            modifiedNanos = info.st_mtimespec.tv_nsec
            changedSeconds = info.st_ctimespec.tv_sec
            changedNanos = info.st_ctimespec.tv_nsec
        }
    }

    private struct Entry {
        let signature: Signature
        let day: Date
        let createdAt: Date
        let parsed: Parsed
        var access: UInt64
    }

    private let lock = NSLock()
    private var entries: [String: Entry] = [:]
    private var serial: UInt64 = 0
    private let byteLimit: Int
    private let fileLimit: Int

    init(byteLimit: Int = 8 * 1_024 * 1_024, fileLimit: Int = 128) {
        self.byteLimit = byteLimit
        self.fileLimit = fileLimit
    }

    func read(_ url: URL, day: Date, now: Date, load: () -> Parsed) -> Value {
        let key = url.standardizedFileURL.path
        let before = Signature(url)
        let cached: Value? = lock.withLock {
            entries = entries.filter { $0.value.day == day }
            serial &+= 1
            guard let before, var entry = entries[key], entry.signature == before,
                  entry.createdAt <= now, now < entry.parsed.validUntil else {
                entries[key] = nil
                return nil
            }
            entry.access = serial
            entries[key] = entry
            return entry.parsed.value
        }
        if let cached { return cached }
        let parsed = load()
        guard parsed.complete, !Task.isCancelled, let before, Signature(url) == before,
              parsed.estimatedBytes <= byteLimit, fileLimit > 0 else { return parsed.value }
        lock.withLock {
            serial &+= 1
            entries[key] = Entry(signature: before, day: day, createdAt: now, parsed: parsed, access: serial)
            var bytes = entries.values.reduce(0) { $0 + max(1, $1.parsed.estimatedBytes) }
            while entries.count > fileLimit || bytes > byteLimit {
                guard let oldest = entries.min(by: { $0.value.access < $1.value.access }) else { break }
                bytes -= max(1, oldest.value.parsed.estimatedBytes)
                entries[oldest.key] = nil
            }
        }
        return parsed.value
    }
}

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
