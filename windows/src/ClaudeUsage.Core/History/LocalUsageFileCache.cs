namespace ClaudeUsage.Core.History;

/// <summary>What one log file contained.</summary>
/// <param name="Value">The parsed result.</param>
/// <param name="EstimatedBytes">Roughly how much memory the value keeps.</param>
/// <param name="IsComplete">False results are never cached, so the file is read again next time.</param>
/// <param name="ValidUntil">When a record dated in the future starts to count, if there is one.</param>
public sealed record LocalUsageParsedFile<TValue>(
    TValue Value,
    long EstimatedBytes,
    bool IsComplete = true,
    DateTimeOffset? ValidUntil = null);

/// <summary>
/// Remembers parsed log files in memory so that unchanged ones are not read again. A changed
/// file is parsed from its start, because finding repeated records needs the whole file.
/// </summary>
public sealed class LocalUsageFileCache<TValue>(
    long byteLimit = LocalUsageFileCache<TValue>.DefaultByteLimit,
    int fileLimit = LocalUsageFileCache<TValue>.DefaultFileLimit)
{
    public const long DefaultByteLimit = 8 * 1024 * 1024;
    public const int DefaultFileLimit = 128;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private long _accessCounter;

    /// <param name="path">The log file.</param>
    /// <param name="day">The start of the local day the value belongs to. A new day forgets the old one.</param>
    /// <param name="now">The time of the scan.</param>
    /// <param name="load">Reads the file. It runs outside the lock and only when it has to.</param>
    public TValue Read(
        string path,
        DateTimeOffset day,
        DateTimeOffset now,
        Func<LocalUsageParsedFile<TValue>> load)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(load);
        var key = Path.GetFullPath(path);
        var before = LocalFileSignature.TryRead(key);
        if (Find(key, before, day, now) is { } hit)
        {
            return hit.Parsed.Value;
        }

        var parsed = load();

        // A file that grew while it was read must be read again next time.
        if (parsed.IsComplete
            && before is { } signature
            && LocalFileSignature.TryRead(key) == signature
            && parsed.EstimatedBytes <= byteLimit
            && fileLimit > 0)
        {
            Store(key, new Entry(signature, day, now, parsed, Access: 0));
        }

        return parsed.Value;
    }

    private Entry? Find(string key, LocalFileSignature? signature, DateTimeOffset day, DateTimeOffset now)
    {
        lock (_gate)
        {
            RemoveOtherDays(day);
            if (_entries.TryGetValue(key, out var entry)
                && entry.Signature == signature
                && entry.CreatedAt <= now
                && (entry.Parsed.ValidUntil is not { } validUntil || now < validUntil))
            {
                _entries[key] = entry with { Access = ++_accessCounter };
                return entry;
            }

            _entries.Remove(key);
            return null;
        }
    }

    private void Store(string key, Entry entry)
    {
        lock (_gate)
        {
            _entries[key] = entry with { Access = ++_accessCounter };
            var bytes = _entries.Values.Sum(SizeOf);
            while (_entries.Count > fileLimit || bytes > byteLimit)
            {
                var oldest = _entries.MinBy(pair => pair.Value.Access);
                bytes -= SizeOf(oldest.Value);
                _entries.Remove(oldest.Key);
            }
        }
    }

    private void RemoveOtherDays(DateTimeOffset day)
    {
        foreach (var key in _entries.Where(pair => pair.Value.Day != day).Select(pair => pair.Key).ToArray())
        {
            _entries.Remove(key);
        }
    }

    private static long SizeOf(Entry entry) => Math.Max(1, entry.Parsed.EstimatedBytes);

    private sealed record Entry(
        LocalFileSignature Signature,
        DateTimeOffset Day,
        DateTimeOffset CreatedAt,
        LocalUsageParsedFile<TValue> Parsed,
        long Access);
}
