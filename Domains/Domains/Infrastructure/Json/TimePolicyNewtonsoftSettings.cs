// Note: This file provides Newtonsoft.Json settings for projects that use it.
// Newtonsoft.Json is used in: Crawler, SnappShopAdmin, SnappShopSellers, SmsReader
// For new code, prefer System.Text.Json with TimePolicyJsonOptions.

#if NETSTANDARD2_0_OR_GREATER || NET6_0_OR_GREATER

namespace Domains.Infrastructure.Json;

/// <summary>
/// Provides Newtonsoft.Json settings that enforce the VWare time policy.
///
/// Usage:
/// <code>
/// JsonSerializerSettings settings = TimePolicyNewtonsoftSettings.Strict;
/// var json = JsonConvert.SerializeObject(obj, settings);
/// var obj = JsonConvert.DeserializeObject&lt;T&gt;(json, settings);
/// </code>
///
/// Note: Requires Newtonsoft.Json package reference. This class uses
/// late binding to avoid hard dependency on Newtonsoft.Json.
///
/// See docs/TimePolicy.md for policy documentation.
/// </summary>
public static class TimePolicyNewtonsoftSettings
{
    /// <summary>
    /// Gets strict Newtonsoft.Json settings.
    /// DateTimeZoneHandling = Utc
    /// DateParseHandling = DateTimeOffset (preferred)
    /// </summary>
    /// <remarks>
    /// This method uses reflection to avoid hard dependency on Newtonsoft.Json.
    /// If Newtonsoft.Json is not available, returns null.
    /// </remarks>
    public static object? GetStrictSettings()
    {
        try
        {
            // Try to get Newtonsoft.Json types via reflection
            var settingsType = Type.GetType("Newtonsoft.Json.JsonSerializerSettings, Newtonsoft.Json");
            if (settingsType == null)
                return null;

            var settings = Activator.CreateInstance(settingsType);
            if (settings == null)
                return null;

            // Set DateTimeZoneHandling = Utc (enum value 1)
            var zoneHandlingProp = settingsType.GetProperty("DateTimeZoneHandling");
            var zoneHandlingType = Type.GetType("Newtonsoft.Json.DateTimeZoneHandling, Newtonsoft.Json");
            if (zoneHandlingProp != null && zoneHandlingType != null)
            {
                var utcValue = Enum.Parse(zoneHandlingType, "Utc");
                zoneHandlingProp.SetValue(settings, utcValue);
            }

            // Set DateParseHandling = DateTimeOffset (enum value 1)
            var parseHandlingProp = settingsType.GetProperty("DateParseHandling");
            var parseHandlingType = Type.GetType("Newtonsoft.Json.DateParseHandling, Newtonsoft.Json");
            if (parseHandlingProp != null && parseHandlingType != null)
            {
                var dtoValue = Enum.Parse(parseHandlingType, "DateTimeOffset");
                parseHandlingProp.SetValue(settings, dtoValue);
            }

            // Set DateFormatHandling = IsoDateFormat (enum value 0)
            var formatHandlingProp = settingsType.GetProperty("DateFormatHandling");
            var formatHandlingType = Type.GetType("Newtonsoft.Json.DateFormatHandling, Newtonsoft.Json");
            if (formatHandlingProp != null && formatHandlingType != null)
            {
                var isoValue = Enum.Parse(formatHandlingType, "IsoDateFormat");
                formatHandlingProp.SetValue(settings, isoValue);
            }

            return settings;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Configuration instructions for Newtonsoft.Json users.
    /// Apply these settings in your code:
    /// </summary>
    public static readonly string ConfigurationInstructions = @"
// Newtonsoft.Json Time Policy Configuration
// Apply in Program.cs or where you configure JSON serialization:

JsonSerializerSettings settings = new JsonSerializerSettings
{
    // All DateTimes are treated as UTC
    DateTimeZoneHandling = DateTimeZoneHandling.Utc,

    // Parse dates as DateTimeOffset (preserves offset info)
    DateParseHandling = DateParseHandling.DateTimeOffset,

    // Use ISO 8601 format for dates
    DateFormatHandling = DateFormatHandling.IsoDateFormat,

    // ISO 8601 format string with Z suffix
    DateFormatString = ""yyyy-MM-ddTHH:mm:ss.fffZ""
};

// Or configure globally:
JsonConvert.DefaultSettings = () => settings;

// See docs/TimePolicy.md for full policy documentation.
";
}

#endif
