using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudeUsage.Core.History;

/// <summary>
/// Writes ISO 8601 text and reads both that and the macOS form, which is a number of seconds since
/// 2001-01-01 UTC. A history file copied from a Mac therefore loads.
/// </summary>
public sealed class UsageHistoryTimestampConverter : JsonConverter<DateTimeOffset>
{
    private static readonly DateTimeOffset MacReferenceDate = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.Number)
        {
            return reader.GetDateTimeOffset();
        }

        try
        {
            return MacReferenceDate.AddSeconds(reader.GetDouble());
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new JsonException("The timestamp is outside the supported range.", exception);
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        DateTimeOffset value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value);
    }
}
