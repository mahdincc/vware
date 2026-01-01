using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Domains.Infrastructure.Json;

/// <summary>
/// JSON converter for DateTimeOffset that normalizes to UTC on deserialization
/// and writes with explicit offset on serialization.
///
/// - Deserialization: Accepts any valid ISO 8601 with offset, converts to UTC
/// - Serialization: Writes as ISO 8601 with explicit offset (or Z for UTC)
///
/// This is the PREFERRED timestamp type for JSON APIs.
///
/// See docs/TimePolicy.md for policy documentation.
/// </summary>
public class StrictUtcDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    private readonly bool _requireExplicitOffset;

    /// <summary>
    /// Creates a new converter.
    /// </summary>
    /// <param name="requireExplicitOffset">
    /// If true, throws when deserializing strings without explicit timezone offset.
    /// If false, assumes UTC for ambiguous strings (backwards compatible).
    /// Default is true (fail-fast).
    /// </param>
    public StrictUtcDateTimeOffsetConverter(bool requireExplicitOffset = true)
    {
        _requireExplicitOffset = requireExplicitOffset;
    }

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            throw new JsonException(
                "[TimePolicy] Cannot deserialize null as non-nullable DateTimeOffset. Use DateTimeOffset? if null is expected.");
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(
                $"[TimePolicy] Expected string for DateTimeOffset, got {reader.TokenType}.");
        }

        var stringValue = reader.GetString();

        if (string.IsNullOrWhiteSpace(stringValue))
        {
            throw new JsonException(
                "[TimePolicy] Cannot deserialize empty string as DateTimeOffset.");
        }

        // Check for explicit offset if required
        if (_requireExplicitOffset && !HasExplicitOffset(stringValue))
        {
            throw new JsonException(
                $"[TimePolicy] DateTimeOffset string lacks explicit timezone offset: '{stringValue}'. " +
                "Include 'Z' or offset like '+03:30'. See docs/TimePolicy.md");
        }

        // Parse with RoundtripKind to respect the offset in the string
        if (!DateTimeOffset.TryParse(stringValue, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal,
                out var dto))
        {
            throw new JsonException(
                $"[TimePolicy] Failed to parse DateTimeOffset from '{stringValue}'. " +
                "Expected ISO 8601 format with timezone.");
        }

        // Normalize to UTC for consistent storage/comparison
        return dto.ToUniversalTime();
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        // Write as ISO 8601 with explicit offset
        // Note: We write the value as-is (not converting to UTC) to preserve
        // the offset if the caller explicitly set one for display purposes.
        // However, typically all stored values should already be UTC.
        writer.WriteStringValue(value.ToString("O", CultureInfo.InvariantCulture));
    }

    private static bool HasExplicitOffset(string s)
    {
        if (string.IsNullOrEmpty(s))
            return false;

        var trimmed = s.Trim();

        // Check for Z suffix (UTC)
        if (trimmed.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
            return true;

        // Check for +/- offset after the time portion
        if (trimmed.Length < 10)
            return false;

        var afterDate = trimmed.Substring(10);

        // Look for + or - that indicates an offset (not the hyphen in date)
        if (afterDate.Contains('T') || afterDate.Contains(' '))
        {
            var plusIndex = afterDate.LastIndexOf('+');
            var minusIndex = afterDate.LastIndexOf('-');
            return plusIndex > 2 || minusIndex > 2;
        }

        return false;
    }
}

/// <summary>
/// JSON converter for nullable DateTimeOffset.
/// </summary>
public class StrictUtcNullableDateTimeOffsetConverter : JsonConverter<DateTimeOffset?>
{
    private readonly StrictUtcDateTimeOffsetConverter _innerConverter;

    public StrictUtcNullableDateTimeOffsetConverter(bool requireExplicitOffset = true)
    {
        _innerConverter = new StrictUtcDateTimeOffsetConverter(requireExplicitOffset);
    }

    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return _innerConverter.Read(ref reader, typeof(DateTimeOffset), options);
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (!value.HasValue)
        {
            writer.WriteNullValue();
            return;
        }

        _innerConverter.Write(writer, value.Value, options);
    }
}
