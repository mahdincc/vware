using System.Text.Json;
using System.Text.Json.Serialization;

namespace Domains.Infrastructure.Json;

/// <summary>
/// Provides preconfigured JsonSerializerOptions that enforce the VWare time policy.
///
/// Features:
/// - DateTime: Requires Kind=Utc, serializes with Z suffix
/// - DateTimeOffset: Normalizes to UTC on read, writes with offset
/// - Rejects ambiguous timestamps without timezone info
///
/// Usage:
/// <code>
/// var json = JsonSerializer.Serialize(obj, TimePolicyJsonOptions.Strict);
/// var obj = JsonSerializer.Deserialize&lt;T&gt;(json, TimePolicyJsonOptions.Strict);
/// </code>
///
/// See docs/TimePolicy.md for policy documentation.
/// </summary>
public static class TimePolicyJsonOptions
{
    /// <summary>
    /// Strict options that fail-fast on ambiguous timestamps.
    /// Use for all new code and external API integrations.
    /// </summary>
    public static JsonSerializerOptions Strict { get; } = CreateStrictOptions();

    /// <summary>
    /// Lenient options that assume UTC for ambiguous timestamps.
    /// Use only for backwards compatibility with legacy systems.
    /// </summary>
    public static JsonSerializerOptions Lenient { get; } = CreateLenientOptions();

    /// <summary>
    /// Creates a new instance of strict options (for when you need to customize further).
    /// </summary>
    public static JsonSerializerOptions CreateStrictOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false,
        };

        // Add strict UTC converters
        options.Converters.Add(new StrictUtcDateTimeConverter());
        options.Converters.Add(new StrictUtcNullableDateTimeConverter());
        options.Converters.Add(new StrictUtcDateTimeOffsetConverter(requireExplicitOffset: true));
        options.Converters.Add(new StrictUtcNullableDateTimeOffsetConverter(requireExplicitOffset: true));

        return options;
    }

    /// <summary>
    /// Creates a new instance of lenient options (for backwards compatibility).
    /// </summary>
    public static JsonSerializerOptions CreateLenientOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false,
        };

        // Add lenient converters that assume UTC for ambiguous timestamps
        options.Converters.Add(new StrictUtcDateTimeConverter());
        options.Converters.Add(new StrictUtcNullableDateTimeConverter());
        options.Converters.Add(new StrictUtcDateTimeOffsetConverter(requireExplicitOffset: false));
        options.Converters.Add(new StrictUtcNullableDateTimeOffsetConverter(requireExplicitOffset: false));

        return options;
    }

    /// <summary>
    /// Applies time policy converters to existing JsonSerializerOptions.
    /// </summary>
    /// <param name="options">The options to configure.</param>
    /// <param name="strict">If true, requires explicit timezone; if false, assumes UTC.</param>
    public static void ApplyTimePolicyConverters(JsonSerializerOptions options, bool strict = true)
    {
        options.Converters.Add(new StrictUtcDateTimeConverter());
        options.Converters.Add(new StrictUtcNullableDateTimeConverter());
        options.Converters.Add(new StrictUtcDateTimeOffsetConverter(requireExplicitOffset: strict));
        options.Converters.Add(new StrictUtcNullableDateTimeOffsetConverter(requireExplicitOffset: strict));
    }
}
