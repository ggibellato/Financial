using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Financial.Api.Json;

internal static class RequestLimits
{
    private const decimal LargestNumber = 1_000_000_000m;
    private const int LongestText = 2_000;

    private const string NumberMessage = "Enter a number between -1,000,000,000 and 1,000,000,000.";
    private const string TextMessage = "Enter a text of 2,000 characters or fewer.";
    private const string EmptyEntryMessage = "A list in the request has an empty entry.";

    public static void AddRequestLimits(this JsonSerializerOptions options)
    {
        options.Converters.Add(new LimitedNumberConverter());
        options.Converters.Add(new LimitedTextConverter());
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(RefuseEmptyEntries);
    }

    private static void RefuseEmptyEntries(JsonTypeInfo type)
    {
        if (type.Kind != JsonTypeInfoKind.Enumerable)
        {
            return;
        }

        type.OnDeserialized = list =>
        {
            if (((IEnumerable)list).Cast<object?>().Contains(null))
            {
                throw new ArgumentException(EmptyEntryMessage);
            }
        };
    }

    private sealed class LimitedNumberConverter : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var number = reader.TokenType == JsonTokenType.String
                ? JsonSerializer.Deserialize<decimal>(ref reader, JsonSerializerOptions.Web)
                : reader.GetDecimal();
            return Math.Abs(number) <= LargestNumber ? number : throw new ArgumentException(NumberMessage);
        }

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
    }

    private sealed class LimitedTextConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            return text is null || text.Length <= LongestText ? text : throw new ArgumentException(TextMessage);
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
    }
}
