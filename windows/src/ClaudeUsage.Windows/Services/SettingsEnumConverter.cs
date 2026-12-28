using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Stores settings enums by name. A value this version does not know is read as an undefined
/// enum value, which <see cref="AppSettings.Normalize"/> replaces with that property's default.
/// One unknown word therefore resets one setting instead of the whole file.
/// </summary>
internal sealed class SettingsEnumConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(NameConverter<>).MakeGenericType(typeToConvert))!;

    private sealed class NameConverter<T> : JsonConverter<T>
        where T : struct, Enum
    {
        private static readonly T Unknown = (T)Enum.ToObject(typeof(T), -1);

        private static readonly IReadOnlyDictionary<T, string> Names =
            Enum.GetValues<T>().ToDictionary(value => value, NameOf);

        private static readonly IReadOnlyDictionary<string, T> Values = Names.ToDictionary(
            entry => entry.Value,
            entry => entry.Key,
            StringComparer.OrdinalIgnoreCase);

        public override T Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                return Values.TryGetValue(reader.GetString()!, out var value) ? value : Unknown;
            }

            if (!reader.TrySkip())
            {
                throw new JsonException("A setting ends unexpectedly.");
            }

            return Unknown;
        }

        /// <summary>An undefined value becomes null, which is read back as the default.</summary>
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(Names.GetValueOrDefault(value));

        private static string NameOf(T value)
        {
            var member = value.ToString();
            return typeof(T).GetField(member)?.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name
                ?? JsonNamingPolicy.CamelCase.ConvertName(member);
        }
    }
}
