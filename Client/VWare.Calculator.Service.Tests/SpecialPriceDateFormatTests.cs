using System;
using System.Globalization;
using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.Time;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Tests that validate the special price date formatting behavior
/// used by the SnappShop discount window calculation.
/// </summary>
public class SpecialPriceDateFormatTests
{
    /// <summary>
    /// Gets the Tehran timezone for the current platform.
    /// </summary>
    private static TimeZoneInfo GetTehranTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
        }
    }

    [Fact]
    public void SpecialPriceStartAt_UsesGregorianTehranTime()
    {
        // Arrange
        var tehranTz = GetTehranTimeZone();
        var clock = new AppClock(tehranTz);

        // Simulate the Core.cs hotspot logic with a fixed UTC time
        // This would be the logic: specialPriceStartAt = _clock.FormatTehran(nowUtc, "yyyy-MM-dd HH:mm:ss");
        var fixedUtcNow = new DateTimeOffset(2024, 6, 15, 8, 30, 0, TimeSpan.Zero);

        // Act
        var specialPriceStartAt = clock.FormatTehran(fixedUtcNow, "yyyy-MM-dd HH:mm:ss");

        // Assert
        specialPriceStartAt.Should().MatchRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$",
            "should be Gregorian format without timezone suffix");

        // Verify it's NOT Persian calendar (no 14xx year)
        var year = int.Parse(specialPriceStartAt.Substring(0, 4));
        year.Should().BeGreaterThanOrEqualTo(2024, "should be Gregorian year, not Persian");
        year.Should().BeLessThan(2100, "should be reasonable Gregorian year");

        // Verify it's Tehran time, not UTC
        // UTC 08:30 + 4:30 (summer) or 3:30 (winter) = ~12:00-13:00 Tehran
        var timePart = specialPriceStartAt.Substring(11, 5); // HH:mm
        var hour = int.Parse(timePart.Substring(0, 2));
        hour.Should().BeInRange(11, 13, "Tehran time should be offset from UTC by ~4 hours");
    }

    [Fact]
    public void SpecialPriceEndAt_AddsDeliveryDaysCorrectly()
    {
        // Arrange
        var tehranTz = GetTehranTimeZone();
        var clock = new AppClock(tehranTz);
        var deliveryDays = 7;

        var fixedUtcNow = new DateTimeOffset(2024, 6, 15, 8, 30, 0, TimeSpan.Zero);

        // Act (simulating: _clock.FormatTehran(nowUtc.AddDays(deliveryDays), "yyyy-MM-dd HH:mm:ss"))
        var specialPriceEndAt = clock.FormatTehran(fixedUtcNow.AddDays(deliveryDays), "yyyy-MM-dd HH:mm:ss");

        // Assert
        var datePart = specialPriceEndAt.Substring(0, 10);
        datePart.Should().Be("2024-06-22", "should be 7 days after June 15");
    }

    [Fact]
    public void SpecialPriceDates_ConsistentFormat_NoPersianCalendar()
    {
        // Arrange
        var tehranTz = GetTehranTimeZone();
        var clock = new AppClock(tehranTz);

        // Test various dates throughout the year
        var testDates = new[]
        {
            new DateTimeOffset(2024, 1, 1, 12, 0, 0, TimeSpan.Zero),   // Winter
            new DateTimeOffset(2024, 3, 21, 12, 0, 0, TimeSpan.Zero),  // Nowruz (Persian new year)
            new DateTimeOffset(2024, 6, 21, 12, 0, 0, TimeSpan.Zero),  // Summer
            new DateTimeOffset(2024, 9, 22, 12, 0, 0, TimeSpan.Zero),  // Autumn
            new DateTimeOffset(2024, 12, 31, 23, 30, 0, TimeSpan.Zero) // Year end (crosses into next day in Tehran)
        };

        foreach (var utcTime in testDates)
        {
            // Act
            var formatted = clock.FormatTehran(utcTime, "yyyy-MM-dd HH:mm:ss");

            // Assert - all should be Gregorian format
            formatted.Should().MatchRegex(@"^20\d{2}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$",
                $"Date {utcTime:O} should format as Gregorian");

            // Verify NOT Persian year (1402, 1403, 1404, etc.)
            var year = int.Parse(formatted.Substring(0, 4));
            year.Should().NotBeInRange(1400, 1500, "should not be Persian calendar year");
        }
    }

    [Fact]
    public void SnappShopApiFormat_MatchesExpectedPattern()
    {
        // Arrange
        var tehranTz = GetTehranTimeZone();
        var clock = new AppClock(tehranTz);

        var utcTime = new DateTimeOffset(2024, 7, 4, 10, 15, 30, TimeSpan.Zero);

        // Act
        var result = clock.FormatTehran(utcTime, "yyyy-MM-dd HH:mm:ss");

        // Assert - SnappShop expects exactly "yyyy-MM-dd HH:mm:ss" format
        // Verify each component
        var parts = result.Split(' ');
        parts.Should().HaveCount(2, "should have date and time parts");

        var dateParts = parts[0].Split('-');
        dateParts.Should().HaveCount(3, "date should have year-month-day");
        dateParts[0].Should().HaveLength(4, "year should be 4 digits");
        dateParts[1].Should().HaveLength(2, "month should be 2 digits");
        dateParts[2].Should().HaveLength(2, "day should be 2 digits");

        var timeParts = parts[1].Split(':');
        timeParts.Should().HaveCount(3, "time should have hour:minute:second");
        timeParts[0].Should().HaveLength(2, "hour should be 2 digits");
        timeParts[1].Should().HaveLength(2, "minute should be 2 digits");
        timeParts[2].Should().HaveLength(2, "second should be 2 digits");
    }
}
