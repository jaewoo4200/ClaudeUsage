using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudeUsage.Core.Gemini;

/// <summary>
/// Everything about the connection that is not a secret. The session itself is stored elsewhere,
/// encrypted.
/// </summary>
public sealed record GeminiConnectionRecords(
    GeminiRecoverySource? Source,
    GeminiRecoveryAttempt? Attempt,
    GeminiRefreshFailure? Failure)
{
    // The names the macOS app uses for the same records.
    private const string SourceKey = "gemini.automaticReconnect.v1";
    private const string AttemptKey = "gemini.recoveryAttempt.v1";
    private const string FailureKey = "gemini.refreshFailure.v1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static GeminiConnectionRecords Empty { get; } = new(null, null, null);

    public bool IsEmpty => this == Empty;

    /// <summary>A record that cannot be read counts as absent and does not affect the others.</summary>
    public static GeminiConnectionRecords FromJson(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Empty;
            }

            var source = Read<GeminiRecoverySource>(document.RootElement, SourceKey);
            return new GeminiConnectionRecords(
                source is { IsValid: true } ? source : null,
                Read<GeminiRecoveryAttempt>(document.RootElement, AttemptKey),
                Read<GeminiRefreshFailure>(document.RootElement, FailureKey));
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public string ToJson()
    {
        var records = new Dictionary<string, object?>
        {
            [SourceKey] = Source,
            [AttemptKey] = Attempt,
            [FailureKey] = Failure,
        };
        return JsonSerializer.Serialize(
            records.Where(record => record.Value is not null).ToDictionary(),
            JsonOptions);
    }

    private static T? Read<T>(JsonElement root, string key)
        where T : class
    {
        if (!root.TryGetProperty(key, out var record))
        {
            return null;
        }

        try
        {
            return record.Deserialize<T>(JsonOptions);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
