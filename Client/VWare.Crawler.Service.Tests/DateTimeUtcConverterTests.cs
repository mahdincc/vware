using System;
using FluentAssertions;
using VWare.Crawler.Service.Infrastructure;
using Xunit;

namespace VWare.Crawler.Service.Tests;

/// <summary>
/// Unit tests for DateTimeUtcConverter.EnsureUtc behavior.
/// Verifies fail-fast semantics for ambiguous timestamps.
/// </summary>
public class DateTimeUtcConverterTests
{
    #region EnsureUtc(DateTime) Tests

    [Fact]
    public void EnsureUtc_WithUtcKind_ReturnsUnchangedValue()
    {
        // Arrange
        var utcTime = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DateTimeUtcConverter.EnsureUtc(utcTime);

        // Assert
        result.DateTime.Should().Be(utcTime);
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void EnsureUtc_WithLocalKind_ConvertsToUtc()
    {
        // Arrange
        var localTime = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Local);
        var expectedUtc = localTime.ToUniversalTime();

        // Act
        var result = DateTimeUtcConverter.EnsureUtc(localTime);

        // Assert
        result.DateTime.Should().Be(expectedUtc);
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void EnsureUtc_WithUnspecifiedKind_ThrowsInvalidOperationException()
    {
        // Arrange
        var unspecifiedTime = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Unspecified);

        // Act
        var act = () => DateTimeUtcConverter.EnsureUtc(unspecifiedTime);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Ambiguous DateTime Kind=Unspecified*")
            .WithMessage("*docs/TimePolicy.md*");
    }

    [Fact]
    public void EnsureUtc_WithUnspecifiedKind_MessageContainsTimestamp()
    {
        // Arrange
        var unspecifiedTime = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Unspecified);

        // Act
        var act = () => DateTimeUtcConverter.EnsureUtc(unspecifiedTime);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*2024-06-15*"); // Should include the problematic value for debugging
    }

    #endregion

    #region EnsureUtc(DateTime, TimeZoneInfo) Tests

    [Fact]
    public void EnsureUtc_WithSourceTimezone_AndUtcKind_ReturnsUtcUnchanged()
    {
        // Arrange
        var utcTime = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Utc);
        var tehranZone = GetTehranTimeZone();

        // Act
        var result = DateTimeUtcConverter.EnsureUtc(utcTime, tehranZone);

        // Assert
        result.DateTime.Should().Be(utcTime);
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void EnsureUtc_WithSourceTimezone_AndLocalKind_ConvertsToUtc()
    {
        // Arrange
        var localTime = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Local);
        var tehranZone = GetTehranTimeZone();
        var expectedUtc = localTime.ToUniversalTime();

        // Act
        var result = DateTimeUtcConverter.EnsureUtc(localTime, tehranZone);

        // Assert
        result.DateTime.Should().Be(expectedUtc);
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void EnsureUtc_WithSourceTimezone_AndUnspecifiedKind_ConvertsFromSourceTimezone()
    {
        // Arrange - 14:30 Tehran time (UTC+3:30 in summer, UTC+4:30 in winter)
        // Using a date in summer when Tehran is UTC+3:30
        var tehranTime = new DateTime(2024, 6, 15, 14, 30, 0, DateTimeKind.Unspecified);
        var tehranZone = GetTehranTimeZone();

        // Act
        var result = DateTimeUtcConverter.EnsureUtc(tehranTime, tehranZone);

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero);
        // Tehran is UTC+3:30 in summer, so 14:30 Tehran = 11:00 UTC
        result.DateTime.Hour.Should().Be(11);
        result.DateTime.Minute.Should().Be(0);
    }

    [Fact]
    public void EnsureUtc_WithSourceTimezone_NullTimezone_ThrowsArgumentNullException()
    {
        // Arrange
        var time = new DateTime(2024, 6, 15, 10, 30, 0, DateTimeKind.Unspecified);

        // Act
        var act = () => DateTimeUtcConverter.EnsureUtc(time, null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    #endregion

    #region Helpers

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

    #endregion
}
