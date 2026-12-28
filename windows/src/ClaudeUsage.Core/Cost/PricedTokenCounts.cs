using System.Text.Json;
using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Cost;

/// <summary>
/// One request's tokens split into the categories that have their own price. A split that
/// cannot be trusted has no counts at all, so the request stays unpriced instead of cheap.
/// </summary>
public sealed record PricedTokenCounts(
    long Input,
    long Output,
    long CacheRead = 0,
    long CacheWriteShort = 0,
    long CacheWriteLong = 0)
{
    public double Prompt => (double)Input + CacheRead + CacheWriteShort + CacheWriteLong;

    /// <summary>Reads the <c>message.usage</c> object of a Claude Code log line.</summary>
    public static PricedTokenCounts? FromClaude(JsonElement usage)
    {
        if (usage.ValueKind != JsonValueKind.Object
            || Required(usage, "input_tokens") is not { } input
            || Required(usage, "output_tokens") is not { } output
            || Optional(usage, "cache_read_input_tokens") is not { } read
            || Optional(usage, "cache_creation_input_tokens") is not { } write)
        {
            return null;
        }

        // A total without its cache lifetimes has no known price: the two lifetimes differ.
        return ReadCacheWrites(usage) is { } writes
               && writes.Short <= write
               && writes.Long == write - writes.Short
            ? new PricedTokenCounts(input, output, read, writes.Short, writes.Long)
            : null;
    }

    /// <summary>Reads the <c>payload.usage</c> object of a Codex request record.</summary>
    public static PricedTokenCounts? FromCodex(JsonElement usage)
    {
        if (usage.ValueKind != JsonValueKind.Object
            || Required(usage, "input_tokens") is not { } input
            || Required(usage, "output_tokens") is not { } output
            || Optional(usage, "cached_input_tokens") is not { } read
            || Optional(usage, "cache_write_input_tokens") is not { } write
            || Optional(usage, "reasoning_output_tokens") is not { } reasoning
            || read > input
            || write > input - read
            || reasoning > output)
        {
            return null;
        }

        // Codex does not record how long a cache write lives, so its price is unknown.
        // Reasoning is already part of the output and must not be added again.
        return write == 0 ? new PricedTokenCounts(input - read, output, read) : null;
    }

    private static (long Short, long Long)? ReadCacheWrites(JsonElement usage)
    {
        if (!usage.TryGetProperty("cache_creation", out var creation)
            || creation.ValueKind != JsonValueKind.Object)
        {
            return (0, 0);
        }

        return Optional(creation, "ephemeral_5m_input_tokens") is { } shortLived
               && Optional(creation, "ephemeral_1h_input_tokens") is { } longLived
            ? (shortLived, longLived)
            : null;
    }

    private static long? Required(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) ? LocalUsageLogReader.ReadCount(value) : null;

    private static long? Optional(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) ? LocalUsageLogReader.ReadCount(value) : 0;
}
