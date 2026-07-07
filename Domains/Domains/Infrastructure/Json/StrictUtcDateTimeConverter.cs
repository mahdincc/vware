using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Domains.Infrastructure.Json;

/// <summary>
/// JSON converter for DateTime that enforces UTC semantics.
/// - Serialization: Writes DateTime as ISO 8601 with 'Z' suffix
/// - Deserialization: Requires Kind=Utc or throws; rejects Unspecified
///
/// Use this converter when DateTime is unavoidable and must be UTC.
/// Prefer DateTimeOffset for new code.
///
/// See docs/TimePolicy.md for policy documentation.
/// </summary>
public class StrictUtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            throw new JsonException(
                "[TimePolicy] Cannot deserialize null as non-nullable DateTime. Use DateTime? if null is expected.");
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(
                $"[TimePolicy] Expected string for DateTime, got {reader.TokenType}.");
        }

        var stringValue = reader.GetString();

        if (string.IsNullOrWhiteSpace(stringValue))
        {
            throw new JsonException(
                "[TimePolicy] Cannot deserialize empty string as DateTime.");
        }

        // Parse with RoundtripKind to preserve timezone info from the string
        if (!DateTime.TryParse(stringValue, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var dt))
        {
            throw new JsonException(
                $"[TimePolicy] Failed to parse DateTime from '{stringValue}'. " +
                "Expected ISO 8601 format with timezone (e.g., '2024-01-15T10:30:00Z').");
        }

        // If parsed as Unspecified, the source didn't have timezone info - reject it
        if (dt.Kind == DateTimeKind.Unspecified)
        {
            throw new JsonException(
                $"[TimePolicy] DateTime deserialized with Kind=Unspecified from '{stringValue}'. " +
                "Include timezone offset (e.g., '2024-01-15T10:30:00Z' or '+03:30'). " +
                "See docs/TimePolicy.md");
        }

        // Convert to UTC if it was Local
        if (dt.Kind == DateTimeKind.Local)
        {
            dt = dt.ToUniversalTime();
        }

        return dt;
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        // Ensure UTC before serialization
        var utcValue = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => throw new JsonException(
                $"[TimePolicy] Cannot serialize DateTime with Kind=Unspecified (value: {value:O}). " +
                "Use DateTime.SpecifyKind() or convert to DateTimeOffset. " +
                "See docs/TimePolicy.md"),
            _ => throw new JsonException($"Unknown DateTimeKind: {value.Kind}")
        };

        // Write as ISO 8601 with Z suffix
        writer.WriteStringValue(utcValue.ToString("O", CultureInfo.InvariantCulture));
    }
}

/// <summary>
/// JSON converter for nullable DateTime that enforces UTC semantics.
/// </summary>
public class StrictUtcNullableDateTimeConverter : JsonConverter<DateTime?>
{
    private readonly StrictUtcDateTimeConverter _innerConverter = new();

    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return _innerConverter.Read(ref reader, typeof(DateTime), options);
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (!value.HasValue)
        {
            writer.WriteNullValue();
            return;
        }

        _innerConverter.Write(writer, value.Value, options);
    }
}
