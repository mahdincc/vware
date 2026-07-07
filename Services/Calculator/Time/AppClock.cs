using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Options;

namespace Calculator.Time;

/// <summary>
/// Production implementation of IAppClock using TimeZoneInfo.
/// Supports both Windows and Linux timezone identifiers.
/// </summary>
public sealed class AppClock : IAppClock
{
    private readonly TimeZoneInfo _businessTimeZone;

    /// <summary>
    /// Creates an AppClock with the specified business timezone.
    /// </summary>
    /// <param name="options">Clock options containing timezone configuration.</param>
    public AppClock(IOptions<AppClockOptions> options)
    {
        var configuredId = options?.Value?.BusinessTimeZone ?? "Asia/Tehran";
        _businessTimeZone = ResolveTimeZone(configuredId);
    }

    /// <summary>
    /// Creates an AppClock with a specific TimeZoneInfo (for testing).
    /// </summary>
    internal AppClock(TimeZoneInfo businessTimeZone)
    {
        _businessTimeZone = businessTimeZone ?? throw new ArgumentNullException(nameof(businessTimeZone));
    }

    /// <summary>
    /// Creates an AppClock with default Tehran timezone (for simple usage without DI).
    /// </summary>
    public AppClock()
    {
        _businessTimeZone = ResolveTimeZone("Asia/Tehran");
    }

    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    /// <inheritdoc />
    public DateTimeOffset TehranNow => ToTehran(UtcNow);

    /// <inheritdoc />
    public TimeZoneInfo BusinessTimeZone => _businessTimeZone;

    /// <inheritdoc />
    public DateTimeOffset ToTehran(DateTimeOffset utcOrOffset)
    {
        // Convert to UTC first (handles any offset), then to business timezone
        var utcTime = utcOrOffset.UtcDateTime;
        var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, _businessTimeZone);
        var tehranOffset = _businessTimeZone.GetUtcOffset(tehranTime);
        return new DateTimeOffset(tehranTime, tehranOffset);
    }

    /// <inheritdoc />
    public string FormatTehran(DateTimeOffset utcOrOffset, string format = "yyyy-MM-dd HH:mm:ss")
    {
        var tehranTime = ToTehran(utcOrOffset);
        return tehranTime.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public string TehranDate(DateTimeOffset utcOrOffset, string format = "yyyy-MM-dd")
    {
        var tehranTime = ToTehran(utcOrOffset);
        return tehranTime.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Resolves the timezone from the configured identifier.
    /// Supports cross-platform resolution with fallback between Linux (IANA) and Windows timezone IDs.
    /// </summary>
    private static TimeZoneInfo ResolveTimeZone(string configuredId)
    {
        // Primary attempt: try the configured ID directly
        if (TryFindTimeZone(configuredId, out var tz))
        {
            return tz;
        }

        // Fallback mappings for Tehran timezone (cross-platform)
        var fallbackId = configuredId switch
        {
            "Asia/Tehran" => "Iran Standard Time",          // Linux -> Windows
            "Iran Standard Time" => "Asia/Tehran",          // Windows -> Linux
            _ => null
        };

        if (fallbackId != null && TryFindTimeZone(fallbackId, out tz))
        {
            return tz;
        }

        // If still not found, provide a clear error message
        throw new InvalidOperationException(
            $"Could not find timezone '{configuredId}'. " +
            $"Tried fallback '{fallbackId}' as well. " +
            "Ensure the timezone ID is valid for your platform. " +
            "Use 'Asia/Tehran' on Linux or 'Iran Standard Time' on Windows.");
    }

    private static bool TryFindTimeZone(string id, [NotNullWhen(true)] out TimeZoneInfo? timeZone)
    {
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = null;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            timeZone = null;
            return false;
        }
    }
}

/// <summary>
/// Configuration options for AppClock.
/// </summary>
public class AppClockOptions
{
    /// <summary>
    /// The IANA or Windows timezone identifier for business operations.
    /// Default: "Asia/Tehran" (IANA) or "Iran Standard Time" (Windows).
    /// </summary>
    public string BusinessTimeZone { get; set; } = "Asia/Tehran";
}
