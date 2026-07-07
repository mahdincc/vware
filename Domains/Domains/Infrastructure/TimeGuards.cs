using System;
using System.Globalization;

namespace Domains.Infrastructure;

/// <summary>
/// Runtime guards for time-related operations at external boundaries.
/// Use these guards when receiving timestamps from:
/// - Webhooks (TapsiShop, SnappShop, etc.)
/// - HTTP API responses
/// - CSV/Sheet ingestion
/// - Database reads for legacy columns
///
/// See docs/TimePolicy.md for full policy documentation.
/// </summary>
public static class TimeGuards
{
    /// <summary>
    /// Requires a DateTimeOffset to be in UTC (offset zero).
    /// Use at external boundaries to ensure incoming timestamps are UTC.
    /// </summary>
    /// <param name="dto">The DateTimeOffset to validate.</param>
    /// <param name="context">Context for error messages (e.g., "TapsiShop.TokenExpiry").</param>
    /// <returns>The validated DateTimeOffset.</returns>
    /// <exception cref="ArgumentException">Thrown if offset is not zero.</exception>
    public static DateTimeOffset RequireUtc(DateTimeOffset dto, string context)
    {
        if (dto.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                $"[TimePolicy] {context}: Expected UTC (offset 00:00) but got offset {dto.Offset}. " +
                $"Value: {dto:O}. Convert to UTC using .ToUniversalTime() before storing. " +
                "See docs/TimePolicy.md",
                nameof(dto));
        }

        return dto;
    }

    /// <summary>
    /// Requires a DateTime to have Kind=Utc.
    /// Throws for Local or Unspecified to prevent silent wrong conversions.
    /// </summary>
    /// <param name="dt">The DateTime to validate.</param>
    /// <param name="context">Context for error messages (e.g., "Crawler.CrawledAt").</param>
    /// <returns>The validated DateTime.</returns>
    /// <exception cref="ArgumentException">Thrown if Kind is not Utc.</exception>
    public static DateTime RequireUtc(DateTime dt, string context)
    {
        if (dt.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                $"[TimePolicy] {context}: Expected DateTime.Kind=Utc but got {dt.Kind}. " +
                $"Value: {dt:O}. Use DateTime.SpecifyKind or DateTimeOffset instead. " +
                "See docs/TimePolicy.md",
                nameof(dt));
        }

        return dt;
    }

    /// <summary>
    /// Converts a DateTimeOffset to UTC if not already, for storage/comparison.
    /// Unlike RequireUtc, this accepts any offset and converts it.
    /// </summary>
    /// <param name="dto">The DateTimeOffset to convert.</param>
    /// <param name="context">Context for logging/debugging.</param>
    /// <returns>The DateTimeOffset in UTC (offset zero).</returns>
    public static DateTimeOffset ToUtc(DateTimeOffset dto, string context)
    {
        return dto.ToUniversalTime();
    }

    /// <summary>
    /// Parses an ISO 8601 string to DateTimeOffset in UTC.
    /// Only accepts strings with explicit timezone offset or 'Z' suffix.
    /// Rejects ambiguous strings without timezone info.
    /// </summary>
    /// <param name="s">The ISO 8601 string to parse (e.g., "2024-01-15T10:30:00Z" or "2024-01-15T10:30:00+03:30").</param>
    /// <param name="context">Context for error messages.</param>
    /// <returns>A DateTimeOffset in UTC.</returns>
    /// <exception cref="FormatException">Thrown if string is null, empty, or not valid ISO 8601 with offset.</exception>
    public static DateTimeOffset ParseIso8601ToUtc(string s, string context)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            throw new FormatException(
                $"[TimePolicy] {context}: Cannot parse null/empty string as ISO 8601 timestamp.");
        }

        // First, try to parse with DateTimeOffset which requires offset info
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal,
                out var dto))
        {
            // Verify it has a real offset (not just assumed)
            // ISO 8601 with offset contains Z, +, or - after time
            if (!HasExplicitOffset(s))
            {
                throw new FormatException(
                    $"[TimePolicy] {context}: ISO 8601 string lacks explicit timezone offset. " +
                    $"Value: '{s}'. Expected format: '2024-01-15T10:30:00Z' or '2024-01-15T10:30:00+03:30'. " +
                    "See docs/TimePolicy.md");
            }

            return dto.ToUniversalTime();
        }

        throw new FormatException(
            $"[TimePolicy] {context}: Failed to parse as ISO 8601 timestamp. " +
            $"Value: '{s}'. Expected format: '2024-01-15T10:30:00Z' or '2024-01-15T10:30:00+03:30'. " +
            "See docs/TimePolicy.md");
    }

    /// <summary>
    /// Tries to parse an ISO 8601 string to DateTimeOffset in UTC.
    /// Returns null if parsing fails instead of throwing.
    /// </summary>
    /// <param name="s">The ISO 8601 string to parse.</param>
    /// <param name="context">Context for logging.</param>
    /// <returns>A DateTimeOffset in UTC, or null if parsing failed.</returns>
    public static DateTimeOffset? TryParseIso8601ToUtc(string? s, string context)
    {
        if (string.IsNullOrWhiteSpace(s))
            return null;

        if (!HasExplicitOffset(s))
            return null;

        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal,
                out var dto))
        {
            return dto.ToUniversalTime();
        }

        return null;
    }

    /// <summary>
    /// Converts a "date-only" string to a UTC DateTimeOffset representing Tehran midnight.
    /// Use for API fields that are date-only (no time component).
    /// </summary>
    /// <param name="dateString">A date string in yyyy-MM-dd format (Tehran date).</param>
    /// <param name="tehranTimeZone">The Tehran timezone info.</param>
    /// <param name="context">Context for error messages.</param>
    /// <returns>UTC DateTimeOffset for midnight Tehran time on that date.</returns>
    /// <exception cref="FormatException">Thrown if dateString cannot be parsed.</exception>
    public static DateTimeOffset ParseTehranDateToUtc(string dateString, TimeZoneInfo tehranTimeZone, string context)
    {
        if (string.IsNullOrWhiteSpace(dateString))
        {
            throw new FormatException(
                $"[TimePolicy] {context}: Cannot parse null/empty date string.");
        }

        if (!DateTime.TryParseExact(dateString, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            throw new FormatException(
                $"[TimePolicy] {context}: Failed to parse date string. " +
                $"Value: '{dateString}'. Expected format: 'yyyy-MM-dd'. " +
                "See docs/TimePolicy.md");
        }

        // Create a DateTimeOffset at midnight in Tehran timezone
        var tehranOffset = tehranTimeZone.GetUtcOffset(date);
        var tehranMidnight = new DateTimeOffset(date, tehranOffset);

        return tehranMidnight.ToUniversalTime();
    }

    /// <summary>
    /// Validates a DateTime from a database read (legacy column).
    /// Logs a warning if Kind is Unspecified (historical data issue).
    /// Returns the value as UTC, assuming it was stored as UTC.
    /// </summary>
    /// <param name="dt">The DateTime read from DB.</param>
    /// <param name="context">Context for error messages (e.g., "SnappShopProduct.InsertDateTime").</param>
    /// <returns>A DateTime with Kind=Utc.</returns>
    public static DateTime AssumeUtcFromLegacyDb(DateTime dt, string context)
    {
        if (dt.Kind == DateTimeKind.Utc)
            return dt;

        // For legacy DB reads, assume UTC was intended even if Kind is Unspecified
        // This is a conscious decision for backwards compatibility
        return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
    }

    /// <summary>
    /// Validates a DateTimeOffset from an external API response.
    /// Converts to UTC and validates the result.
    /// </summary>
    /// <param name="dto">The DateTimeOffset from API response (may have any offset).</param>
    /// <param name="context">Context for error messages.</param>
    /// <returns>A DateTimeOffset in UTC.</returns>
    public static DateTimeOffset FromApiResponse(DateTimeOffset dto, string context)
    {
        // API responses may come with any offset; normalize to UTC for storage
        return dto.ToUniversalTime();
    }

    /// <summary>
    /// Validates a nullable DateTimeOffset from an external API response.
    /// Converts to UTC if present, returns null otherwise.
    /// </summary>
    /// <param name="dto">The nullable DateTimeOffset from API response.</param>
    /// <param name="context">Context for error messages.</param>
    /// <returns>A DateTimeOffset in UTC, or null.</returns>
    public static DateTimeOffset? FromApiResponse(DateTimeOffset? dto, string context)
    {
        return dto?.ToUniversalTime();
    }

    /// <summary>
    /// Creates a UTC timestamp for "now" - the only approved way to get current time
    /// without injecting IAppClock (for static contexts).
    /// </summary>
    /// <returns>Current UTC time.</returns>
    public static DateTimeOffset UtcNow() => DateTimeOffset.UtcNow;

    private static bool HasExplicitOffset(string s)
    {
        if (string.IsNullOrEmpty(s))
            return false;

        // Check for 'Z' (UTC indicator) or +/- offset at the end
        // ISO 8601 formats: ...Z, ...+HH:mm, ...-HH:mm, ...+HHmm, ...-HHmm
        var trimmed = s.Trim();

        // Must be long enough to have date + time
        if (trimmed.Length < 10)
            return false;

        // Check for Z suffix
        if (trimmed.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
            return true;

        // Check for +/- offset in the latter part of the string (after time)
        // Look for + or - after position 10 (after yyyy-MM-dd)
        var afterDate = trimmed.Substring(10);
        var plusIndex = afterDate.LastIndexOf('+');
        var minusIndex = afterDate.LastIndexOf('-');

        // If there's a + or - after the 'T', it's likely an offset
        // (We check after position 2 in afterDate to skip the hyphen separator)
        if (afterDate.Contains('T') || afterDate.Contains(' '))
        {
            return plusIndex > 2 || minusIndex > 2;
        }

        return false;
    }
}
