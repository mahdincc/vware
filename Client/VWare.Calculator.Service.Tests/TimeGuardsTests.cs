using System;
using System.Globalization;
using Domains.Infrastructure;
using FluentAssertions;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Tests for TimeGuards utility class.
/// Validates fail-fast behavior at external boundaries.
/// </summary>
public class TimeGuardsTests
{
    #region RequireUtc (DateTimeOffset)

    [Fact]
    public void RequireUtc_DateTimeOffset_AcceptsUtc()
    {
        // Arrange
        var dto = new DateTimeOffset(2024, 1, 15, 10, 30, 0, TimeSpan.Zero);

        // Act
        var result = TimeGuards.RequireUtc(dto, "Test.Context");

        // Assert
        result.Should().Be(dto);
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void RequireUtc_DateTimeOffset_RejectsNonZeroOffset()
    {
        // Arrange - Tehran offset (+03:30)
        var tehranOffset = TimeSpan.FromHours(3.5);
        var dto = new DateTimeOffset(2024, 1, 15, 14, 0, 0, tehranOffset);

        // Act & Assert
        var action = () => TimeGuards.RequireUtc(dto, "Test.TehranTime");
        action.Should().Throw<ArgumentException>()
            .WithMessage("*Expected UTC*offset 00:00*got offset 03:30*");
    }

    [Fact]
    public void RequireUtc_DateTimeOffset_ErrorMessageContainsContext()
    {
        // Arrange
        var dto = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.FromHours(1));

        // Act & Assert
        var action = () => TimeGuards.RequireUtc(dto, "TapsiShop.TokenExpiry");
        action.Should().Throw<ArgumentException>()
            .WithMessage("*TapsiShop.TokenExpiry*");
    }

    #endregion

    #region RequireUtc (DateTime)

    [Fact]
    public void RequireUtc_DateTime_AcceptsUtcKind()
    {
        // Arrange
        var dt = DateTime.SpecifyKind(new DateTime(2024, 1, 15, 10, 30, 0), DateTimeKind.Utc);

        // Act
        var result = TimeGuards.RequireUtc(dt, "Test.Context");

        // Assert
        result.Should().Be(dt);
        result.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void RequireUtc_DateTime_RejectsLocalKind()
    {
        // Arrange
        var dt = DateTime.SpecifyKind(new DateTime(2024, 1, 15, 10, 30, 0), DateTimeKind.Local);

        // Act & Assert
        var action = () => TimeGuards.RequireUtc(dt, "Test.LocalTime");
        action.Should().Throw<ArgumentException>()
            .WithMessage("*Expected DateTime.Kind=Utc*got Local*");
    }

    [Fact]
    public void RequireUtc_DateTime_RejectsUnspecifiedKind()
    {
        // Arrange - Default Kind is Unspecified
        var dt = new DateTime(2024, 1, 15, 10, 30, 0);

        // Act & Assert
        var action = () => TimeGuards.RequireUtc(dt, "Test.AmbiguousTime");
        action.Should().Throw<ArgumentException>()
            .WithMessage("*Expected DateTime.Kind=Utc*got Unspecified*");
    }

    #endregion

    #region ParseIso8601ToUtc

    [Theory]
    [InlineData("2024-01-15T10:30:00Z")]
    [InlineData("2024-01-15T10:30:00.000Z")]
    [InlineData("2024-01-15T14:00:00+03:30")]
    [InlineData("2024-01-15T07:00:00-03:30")]
    public void ParseIso8601ToUtc_AcceptsValidFormats(string input)
    {
        // Act
        var result = TimeGuards.ParseIso8601ToUtc(input, "Test.Valid");

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero, "result should be in UTC");
    }

    [Fact]
    public void ParseIso8601ToUtc_ConvertsToUtc()
    {
        // Arrange - Tehran time (+03:30)
        var input = "2024-01-15T14:00:00+03:30";

        // Act
        var result = TimeGuards.ParseIso8601ToUtc(input, "Test.Tehran");

        // Assert - 14:00 Tehran = 10:30 UTC
        result.Hour.Should().Be(10);
        result.Minute.Should().Be(30);
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void ParseIso8601ToUtc_RejectsNoOffset()
    {
        // Arrange - No offset indicator
        var input = "2024-01-15T10:30:00";

        // Act & Assert
        var action = () => TimeGuards.ParseIso8601ToUtc(input, "Test.NoOffset");
        action.Should().Throw<FormatException>()
            .WithMessage("*lacks explicit timezone offset*");
    }

    [Fact]
    public void ParseIso8601ToUtc_RejectsNull()
    {
        // Act & Assert
        var action = () => TimeGuards.ParseIso8601ToUtc(null!, "Test.Null");
        action.Should().Throw<FormatException>()
            .WithMessage("*Cannot parse null/empty*");
    }

    [Fact]
    public void ParseIso8601ToUtc_RejectsEmpty()
    {
        // Act & Assert
        var action = () => TimeGuards.ParseIso8601ToUtc("", "Test.Empty");
        action.Should().Throw<FormatException>()
            .WithMessage("*Cannot parse null/empty*");
    }

    [Fact]
    public void ParseIso8601ToUtc_RejectsInvalidFormat()
    {
        // Act & Assert
        var action = () => TimeGuards.ParseIso8601ToUtc("not-a-date", "Test.Invalid");
        action.Should().Throw<FormatException>()
            .WithMessage("*Failed to parse*");
    }

    #endregion

    #region TryParseIso8601ToUtc

    [Fact]
    public void TryParseIso8601ToUtc_ReturnsValueForValid()
    {
        // Arrange
        var input = "2024-01-15T10:30:00Z";

        // Act
        var result = TimeGuards.TryParseIso8601ToUtc(input, "Test.Valid");

        // Assert
        result.Should().NotBeNull();
        result!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void TryParseIso8601ToUtc_ReturnsNullForNoOffset()
    {
        // Arrange
        var input = "2024-01-15T10:30:00";

        // Act
        var result = TimeGuards.TryParseIso8601ToUtc(input, "Test.NoOffset");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void TryParseIso8601ToUtc_ReturnsNullForNull()
    {
        // Act
        var result = TimeGuards.TryParseIso8601ToUtc(null, "Test.Null");

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region ParseTehranDateToUtc

    [Fact]
    public void ParseTehranDateToUtc_ConvertsToUtcMidnight()
    {
        // Arrange
        var dateString = "2024-01-15";
        var tehranZone = TimeZoneInfo.FindSystemTimeZoneById(
            OperatingSystem.IsWindows() ? "Iran Standard Time" : "Asia/Tehran");

        // Act
        var result = TimeGuards.ParseTehranDateToUtc(dateString, tehranZone, "Test.Date");

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero);
        // Midnight Tehran is 20:30 UTC previous day (standard time, +03:30)
        result.Date.Should().Be(new DateTime(2024, 1, 14));
    }

    [Fact]
    public void ParseTehranDateToUtc_RejectsInvalidFormat()
    {
        // Arrange
        var tehranZone = TimeZoneInfo.Utc; // Using UTC just to test the parsing

        // Act & Assert
        var action = () => TimeGuards.ParseTehranDateToUtc("15/01/2024", tehranZone, "Test.BadFormat");
        action.Should().Throw<FormatException>()
            .WithMessage("*Expected format: 'yyyy-MM-dd'*");
    }

    #endregion

    #region AssumeUtcFromLegacyDb

    [Fact]
    public void AssumeUtcFromLegacyDb_PreservesUtcKind()
    {
        // Arrange
        var dt = DateTime.SpecifyKind(new DateTime(2024, 1, 15, 10, 30, 0), DateTimeKind.Utc);

        // Act
        var result = TimeGuards.AssumeUtcFromLegacyDb(dt, "Test.Utc");

        // Assert
        result.Should().Be(dt);
        result.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void AssumeUtcFromLegacyDb_ConvertsUnspecifiedToUtc()
    {
        // Arrange
        var dt = new DateTime(2024, 1, 15, 10, 30, 0); // Unspecified Kind

        // Act
        var result = TimeGuards.AssumeUtcFromLegacyDb(dt, "Test.Legacy");

        // Assert
        result.Kind.Should().Be(DateTimeKind.Utc);
        result.Hour.Should().Be(10); // Same hour, just reinterpreted as UTC
    }

    #endregion

    #region FromApiResponse

    [Fact]
    public void FromApiResponse_NormalizesToUtc()
    {
        // Arrange - Tehran time (+03:30)
        var tehranOffset = TimeSpan.FromHours(3.5);
        var dto = new DateTimeOffset(2024, 1, 15, 14, 0, 0, tehranOffset);

        // Act
        var result = TimeGuards.FromApiResponse(dto, "Test.Api");

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero);
        result.Hour.Should().Be(10); // 14:00 Tehran = 10:30 UTC
        result.Minute.Should().Be(30);
    }

    [Fact]
    public void FromApiResponse_NullableReturnsNull()
    {
        // Arrange
        DateTimeOffset? dto = null;

        // Act
        var result = TimeGuards.FromApiResponse(dto, "Test.Null");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void FromApiResponse_NullableNormalizesToUtc()
    {
        // Arrange
        DateTimeOffset? dto = new DateTimeOffset(2024, 1, 15, 14, 0, 0, TimeSpan.FromHours(3.5));

        // Act
        var result = TimeGuards.FromApiResponse(dto, "Test.Nullable");

        // Assert
        result.Should().NotBeNull();
        result!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    #endregion

    #region UtcNow

    [Fact]
    public void UtcNow_ReturnsUtcOffset()
    {
        // Act
        var result = TimeGuards.UtcNow();

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void UtcNow_ReturnsRecentTime()
    {
        // Arrange
        var before = DateTimeOffset.UtcNow;

        // Act
        var result = TimeGuards.UtcNow();

        // Assert
        var after = DateTimeOffset.UtcNow;
        result.Should().BeOnOrAfter(before);
        result.Should().BeOnOrBefore(after);
    }

    #endregion
}
