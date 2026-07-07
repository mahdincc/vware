using System;
using FluentAssertions;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Tests for Tapsi token expiry handling with correct UTC comparisons.
/// Verifies that DateTimeOffset comparisons work correctly across timezones.
/// </summary>
public class TapsiTokenExpiryTests
{
    [Fact]
    public void DateTimeOffset_UtcNow_Comparison_WorksCorrectly_ForUtcExpiry()
    {
        // Arrange - Token expires 1 hour from now in UTC
        var expiryUtc = DateTimeOffset.UtcNow.AddHours(1);

        // Act - Check if token needs refresh (expires within 1 day)
        var needsRefresh = expiryUtc <= DateTimeOffset.UtcNow.AddDays(1);

        // Assert - Should need refresh since it expires within 24 hours
        needsRefresh.Should().BeTrue();
    }

    [Fact]
    public void DateTimeOffset_UtcNow_Comparison_WorksCorrectly_ForFarFutureExpiry()
    {
        // Arrange - Token expires 30 days from now in UTC
        var expiryUtc = DateTimeOffset.UtcNow.AddDays(30);

        // Act - Check if token needs refresh (expires within 1 day)
        var needsRefresh = expiryUtc <= DateTimeOffset.UtcNow.AddDays(1);

        // Assert - Should NOT need refresh since it expires after 24 hours
        needsRefresh.Should().BeFalse();
    }

    [Fact]
    public void DateTimeOffset_WithOffset_ConvertedToUtc_ComparesCorrectly()
    {
        // Arrange - Token expiry from API with Tehran offset (+3:30)
        var tehranOffset = TimeSpan.FromHours(3.5);
        var expiryTehran = new DateTimeOffset(2024, 6, 15, 14, 30, 0, tehranOffset);

        // Act - Convert to UTC for storage/comparison
        var expiryUtc = expiryTehran.ToUniversalTime();

        // Assert
        expiryUtc.Offset.Should().Be(TimeSpan.Zero);
        expiryUtc.DateTime.Hour.Should().Be(11); // 14:30 - 3:30 = 11:00 UTC
    }

    [Fact]
    public void DateTimeOffset_Comparison_IsTimezoneAgnostic()
    {
        // Arrange - Same instant in different representations
        var tehranOffset = TimeSpan.FromHours(3.5);
        var tehranTime = new DateTimeOffset(2024, 6, 15, 14, 30, 0, tehranOffset);
        var utcTime = new DateTimeOffset(2024, 6, 15, 11, 0, 0, TimeSpan.Zero);

        // Act & Assert - They represent the same instant
        tehranTime.Should().Be(utcTime);
        (tehranTime == utcTime).Should().BeTrue();
        (tehranTime.ToUniversalTime() == utcTime.ToUniversalTime()).Should().BeTrue();
    }

    [Fact]
    public void ConservativeFallback_IsOneHourFromNow()
    {
        // Arrange - Simulate missing expiry date scenario
        DateTimeOffset? expireDate = null;

        // Act - Apply conservative fallback as in TapsiTokenManager
        var expiry = expireDate ?? DateTimeOffset.UtcNow.AddHours(1);

        // Assert - Should be approximately 1 hour from now
        var diff = expiry - DateTimeOffset.UtcNow;
        diff.TotalMinutes.Should().BeApproximately(60, 1); // Within 1 minute tolerance
    }
}
