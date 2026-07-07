using System;

namespace VWare.Calculator.Service.Infrastructure.Time;

/// <summary>
/// Provides centralized time operations with proper timezone handling.
/// All internal timestamps should be UTC; business/display times should use Tehran timezone.
/// </summary>
public interface IAppClock
{
    /// <summary>
    /// Gets the current UTC time.
    /// </summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>
    /// Gets the current time in Tehran business timezone.
    /// </summary>
    DateTimeOffset TehranNow { get; }

    /// <summary>
    /// Converts a UTC or offset-aware timestamp to Tehran timezone.
    /// </summary>
    /// <param name="utcOrOffset">A DateTimeOffset value (any offset, converted to Tehran).</param>
    /// <returns>The equivalent time in Tehran timezone.</returns>
    DateTimeOffset ToTehran(DateTimeOffset utcOrOffset);

    /// <summary>
    /// Formats a timestamp in Tehran timezone using the specified format.
    /// </summary>
    /// <param name="utcOrOffset">A DateTimeOffset value to format.</param>
    /// <param name="format">The format string (default: "yyyy-MM-dd HH:mm:ss").</param>
    /// <returns>Gregorian formatted string in Tehran time.</returns>
    string FormatTehran(DateTimeOffset utcOrOffset, string format = "yyyy-MM-dd HH:mm:ss");

    /// <summary>
    /// Formats the date portion of a timestamp in Tehran timezone.
    /// </summary>
    /// <param name="utcOrOffset">A DateTimeOffset value to format.</param>
    /// <param name="format">The format string (default: "yyyy-MM-dd").</param>
    /// <returns>Gregorian date string in Tehran time.</returns>
    string TehranDate(DateTimeOffset utcOrOffset, string format = "yyyy-MM-dd");

    /// <summary>
    /// Gets the configured business timezone info.
    /// </summary>
    TimeZoneInfo BusinessTimeZone { get; }
}
