using System;
using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.Options;
using VWare.Calculator.Service.Infrastructure.Time;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Tests for AppClock implementation.
/// Validates proper UTC/Tehran timezone handling, Gregorian formatting,
/// and cross-platform behavior.
/// </summary>
public class AppClockTests
{
    private readonly TimeZoneInfo _tehranZone;
    private readonly IAppClock _clock;

    public AppClockTests()
    {
        // Get the Tehran timezone (cross-platform)
        _tehranZone = TimeZoneInfo.FindSystemTimeZoneById(
            OperatingSystem.IsWindows() ? "Iran Standard Time" : "Asia/Tehran");

        // Create clock with Tehran timezone
        _clock = CreateClock(_tehranZone);
    }

    private static IAppClock CreateClock(TimeZoneInfo tz)
    {
        return new AppClock(Options.Create(new AppClockOptions
        {
            BusinessTimeZone = tz.Id
        }));
    }

    #region UtcNow

    [Fact]
    public void UtcNow_ReturnsZeroOffset()
    {
        // Act
        var now = _clock.UtcNow;

        // Assert
        now.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void UtcNow_ReturnsRecentTime()
    {
        // Arrange
        var before = DateTimeOffset.UtcNow;

        // Act
        var now = _clock.UtcNow;

        // Assert
        var after = DateTimeOffset.UtcNow;
        now.Should().BeOnOrAfter(before);
        now.Should().BeOnOrBefore(after);
    }

    #endregion

    #region TehranNow

    [Fact]
    public void TehranNow_HasTehranOffset()
    {
        // Act
        var tehranNow = _clock.TehranNow;

        // Assert - Tehran offset is +03:30 or +04:30 (DST, though Iran doesn't observe DST currently)
        var validOffsets = new[] { TimeSpan.FromHours(3.5), TimeSpan.FromHours(4.5) };
        validOffsets.Should().Contain(tehranNow.Offset,
            "Tehran offset should be +03:30 or +04:30");
    }

    [Fact]
    public void TehranNow_RepresentsSameInstantAsUtcNow()
    {
        // Act
        var utcNow = _clock.UtcNow;
        var tehranNow = _clock.TehranNow;

        // Assert - Should be the same instant (within small tolerance for test execution time)
        var utcFromTehran = tehranNow.ToUniversalTime();
        utcFromTehran.Should().BeCloseTo(utcNow, TimeSpan.FromSeconds(1));
    }

    #endregion

    #region ToTehran

    [Fact]
    public void ToTehran_ConvertsFromUtc()
    {
        // Arrange - 10:00 UTC on a day without DST
        var utc = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.Zero);

        // Act
        var tehran = _clock.ToTehran(utc);

        // Assert - Tehran is +03:30 ahead of UTC
        tehran.Hour.Should().Be(13);
        tehran.Minute.Should().Be(30);
        tehran.Offset.Should().Be(TimeSpan.FromHours(3.5));
    }

    [Fact]
    public void ToTehran_RoundTrip_PreservesInstant()
    {
        // Arrange
        var original = new DateTimeOffset(2024, 6, 15, 10, 30, 45, TimeSpan.Zero);

        // Act
        var tehran = _clock.ToTehran(original);
        var backToUtc = tehran.ToUniversalTime();

        // Assert - Should represent the same instant
        backToUtc.Should().Be(original);
    }

    [Fact]
    public void ToTehran_FromAnyOffset_ConvertsCorrectly()
    {
        // Arrange - A time in +05:00 timezone
        var source = new DateTimeOffset(2024, 1, 15, 15, 0, 0, TimeSpan.FromHours(5));

        // Act
        var tehran = _clock.ToTehran(source);

        // Assert - 15:00+05:00 = 10:00 UTC = 13:30 Tehran
        tehran.Hour.Should().Be(13);
        tehran.Minute.Should().Be(30);
    }

    [Theory]
    [InlineData(2024, 1, 1)]   // Winter (no DST)
    [InlineData(2024, 6, 15)]  // Summer (no DST in Iran since 2022)
    [InlineData(2024, 12, 31)] // End of year
    public void ToTehran_WorksForVariousDates(int year, int month, int day)
    {
        // Arrange
        var utc = new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero);

        // Act
        var tehran = _clock.ToTehran(utc);

        // Assert - Should have Tehran offset and correct time
        tehran.Offset.Should().Be(TimeSpan.FromHours(3.5));
        tehran.Hour.Should().Be(15); // 12:00 UTC + 03:30 = 15:30
        tehran.Minute.Should().Be(30);
    }

    #endregion

    #region FormatTehran

    [Fact]
    public void FormatTehran_UsesGregorianCalendar()
    {
        // Arrange - A date that would have different Persian year
        var utc = new DateTimeOffset(2024, 3, 21, 0, 0, 0, TimeSpan.Zero); // Nowruz

        // Act
        var formatted = _clock.FormatTehran(utc, "yyyy-MM-dd");

        // Assert - Should be Gregorian, NOT Persian
        formatted.Should().StartWith("2024-03-21");
        formatted.Should().NotContain("1403"); // Persian year
    }

    [Fact]
    public void FormatTehran_UsesInvariantCulture()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 1, 15, 10, 30, 45, TimeSpan.Zero);

        // Act
        var formatted = _clock.FormatTehran(utc, "yyyy-MM-dd HH:mm:ss");

        // Assert - Should use Arabic numerals, not Persian numerals
        formatted.Should().MatchRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$");
        formatted.Should().NotContainAny("۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹");
    }

    [Fact]
    public void FormatTehran_ConvertsTimeToTehran()
    {
        // Arrange - 10:00 UTC
        var utc = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.Zero);

        // Act
        var formatted = _clock.FormatTehran(utc, "HH:mm");

        // Assert - Tehran time (+03:30)
        formatted.Should().Be("13:30");
    }

    [Fact]
    public void FormatTehran_DefaultFormat()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.Zero);

        // Act
        var formatted = _clock.FormatTehran(utc); // Default format

        // Assert
        formatted.Should().MatchRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$");
    }

    #endregion

    #region TehranDate

    [Fact]
    public void TehranDate_ReturnsDateOnly()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 1, 15, 23, 0, 0, TimeSpan.Zero);

        // Act
        var date = _clock.TehranDate(utc);

        // Assert - 23:00 UTC is 02:30 next day in Tehran
        date.Should().Be("2024-01-16");
    }

    [Fact]
    public void TehranDate_DefaultFormat()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.Zero);

        // Act
        var date = _clock.TehranDate(utc);

        // Assert
        date.Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}$");
    }

    [Fact]
    public void TehranDate_CustomFormat()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.Zero);

        // Act
        var date = _clock.TehranDate(utc, "yyyy/MM/dd");

        // Assert
        date.Should().Be("2024/01/15");
    }

    #endregion

    #region BusinessTimeZone

    [Fact]
    public void BusinessTimeZone_ReturnsTehranZone()
    {
        // Act
        var tz = _clock.BusinessTimeZone;

        // Assert - Should be Tehran timezone (ID may differ by platform)
        tz.BaseUtcOffset.Should().Be(TimeSpan.FromHours(3.5));
    }

    #endregion

    #region Cross-Platform Tests

    [Fact]
    public void Clock_WorksWithWindowsTimezoneId()
    {
        // Arrange - Create clock with Windows ID (may fail on Linux if IANA fallback isn't working)
        IAppClock? clock = null;
        Exception? exception = null;

        try
        {
            clock = new AppClock(Options.Create(new AppClockOptions
            {
                BusinessTimeZone = "Iran Standard Time"
            }));
        }
        catch (Exception ex)
        {
            exception = ex;
        }

        // Assert - Should work on Windows, may fail on Linux (that's OK for this test)
        if (OperatingSystem.IsWindows())
        {
            exception.Should().BeNull();
            clock.Should().NotBeNull();
        }
    }

    [Fact]
    public void Clock_WorksWithIanaTimezoneId()
    {
        // Arrange - Create clock with IANA ID (may fail on Windows if fallback isn't working)
        IAppClock? clock = null;
        Exception? exception = null;

        try
        {
            clock = new AppClock(Options.Create(new AppClockOptions
            {
                BusinessTimeZone = "Asia/Tehran"
            }));
        }
        catch (Exception ex)
        {
            exception = ex;
        }

        // Assert - Should work on Linux, may fail on older Windows
        if (!OperatingSystem.IsWindows())
        {
            exception.Should().BeNull();
            clock.Should().NotBeNull();
        }
    }

    #endregion

    #region Determinism Tests

    [Fact]
    public void FormatTehran_IsDeterministic()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 6, 15, 10, 30, 45, TimeSpan.Zero);

        // Act - Call multiple times
        var result1 = _clock.FormatTehran(utc, "yyyy-MM-dd HH:mm:ss");
        var result2 = _clock.FormatTehran(utc, "yyyy-MM-dd HH:mm:ss");
        var result3 = _clock.FormatTehran(utc, "yyyy-MM-dd HH:mm:ss");

        // Assert - All should be identical
        result1.Should().Be(result2);
        result2.Should().Be(result3);
    }

    [Fact]
    public void ToTehran_IsDeterministic()
    {
        // Arrange
        var utc = new DateTimeOffset(2024, 6, 15, 10, 30, 45, TimeSpan.Zero);

        // Act - Call multiple times
        var result1 = _clock.ToTehran(utc);
        var result2 = _clock.ToTehran(utc);
        var result3 = _clock.ToTehran(utc);

        // Assert - All should be identical
        result1.Should().Be(result2);
        result2.Should().Be(result3);
    }

    #endregion
}
