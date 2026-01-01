using System;

namespace VWare.Crawler.Service.Infrastructure;

/// <summary>
/// Provides fail-fast UTC conversion utilities that reject ambiguous timestamps.
/// Part of the solution time policy: store UTC, display Tehran via IAppClock.
/// See docs/TimePolicy.md for full policy documentation.
/// </summary>
public static class DateTimeUtcConverter
{
    /// <summary>
    /// Converts a DateTime to DateTimeOffset, ensuring UTC semantics.
    /// Throws for Unspecified kind to prevent silent wrong conversions.
    /// </summary>
    /// <param name="timestamp">The timestamp to convert.</param>
    /// <returns>A DateTimeOffset with UTC offset (TimeSpan.Zero).</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when timestamp.Kind is Unspecified, as the source timezone is ambiguous.
    /// </exception>
    public static DateTimeOffset EnsureUtc(DateTime timestamp)
    {
        return timestamp.Kind switch
        {
            DateTimeKind.Utc => new DateTimeOffset(timestamp, TimeSpan.Zero),
            DateTimeKind.Local => new DateTimeOffset(timestamp.ToUniversalTime(), TimeSpan.Zero),
            DateTimeKind.Unspecified => throw new InvalidOperationException(
                $"Ambiguous DateTime Kind=Unspecified (value: {timestamp:O}). " +
                "Use DateTimeOffset or specify Kind explicitly. " +
                "See docs/TimePolicy.md for guidance."),
            _ => throw new InvalidOperationException($"Unknown DateTimeKind: {timestamp.Kind}")
        };
    }

    /// <summary>
    /// Converts a DateTime to DateTimeOffset, treating Unspecified as the specified source timezone.
    /// Use this only when the source timezone is definitively known (e.g., from a specific API contract).
    /// </summary>
    /// <param name="timestamp">The timestamp to convert.</param>
    /// <param name="sourceTimeZone">The timezone to assume for Unspecified timestamps.</param>
    /// <returns>A DateTimeOffset with UTC offset (TimeSpan.Zero).</returns>
    public static DateTimeOffset EnsureUtc(DateTime timestamp, TimeZoneInfo sourceTimeZone)
    {
        ArgumentNullException.ThrowIfNull(sourceTimeZone);

        return timestamp.Kind switch
        {
            DateTimeKind.Utc => new DateTimeOffset(timestamp, TimeSpan.Zero),
            DateTimeKind.Local => new DateTimeOffset(timestamp.ToUniversalTime(), TimeSpan.Zero),
            DateTimeKind.Unspecified => ConvertFromTimeZone(timestamp, sourceTimeZone),
            _ => throw new InvalidOperationException($"Unknown DateTimeKind: {timestamp.Kind}")
        };
    }

    private static DateTimeOffset ConvertFromTimeZone(DateTime timestamp, TimeZoneInfo sourceTimeZone)
    {
        // Create a DateTimeOffset in the source timezone, then convert to UTC
        var offset = sourceTimeZone.GetUtcOffset(timestamp);
        var dto = new DateTimeOffset(timestamp, offset);
        return dto.ToUniversalTime();
    }
}
