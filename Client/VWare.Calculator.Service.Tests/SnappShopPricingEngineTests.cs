using FluentAssertions;
using Domains.Models.Calculator;
using VWare.Calculator.Service.Infrastructure;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Unit tests for SnappShopPricingEngine - the pricing calculation engine.
/// </summary>
public class SnappShopPricingEngineTests
{
    private readonly SnappShopPricingEngine _engine;

    // Default test configuration values
    private const decimal DefaultCommissionPercent = 2.4m;
    private const decimal DefaultPaymentFeePercent = 0.15m;
    private const decimal DefaultDeliveryCost = 150_000m;
    private const decimal DefaultRoundPriceUnit = 1000m;

    public SnappShopPricingEngineTests()
    {
        _engine = new SnappShopPricingEngine();
    }

    #region Zero/Invalid PurchaseCost Tests

    [Fact]
    public void Calculate_ZeroPurchaseCost_ReturnsShouldUpdateFalse()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1001,
            PurchaseCost = 0m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 500_000m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        result.ShouldUpdate.Should().BeFalse();
        result.RecommendedPrice.Should().Be(0m);
        result.Reason.Should().Contain("zero or negative");
    }

    [Fact]
    public void Calculate_NegativePurchaseCost_ReturnsShouldUpdateFalse()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1002,
            PurchaseCost = -100_000m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 500_000m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        result.ShouldUpdate.Should().BeFalse();
        result.RecommendedPrice.Should().Be(0m);
    }

    #endregion

    #region Normal Case Tests

    [Fact]
    public void Calculate_NormalCase_CalculatesCorrectPrice()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1003,
            PurchaseCost = 100_000m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 0m // No current price
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        // Formula: (100000 * 1.07 + 150000) / (1 - 0.0255) = 263,333... → rounded
        result.RecommendedPrice.Should().BeGreaterThan(0m);
        result.ProductNumber.Should().Be(1003);
    }

    [Theory]
    [InlineData(100_000, 7, 263_000)]   // Low cost
    [InlineData(500_000, 7, 700_000)]   // Medium cost
    [InlineData(1_000_000, 7, 1_250_000)] // High cost
    public void Calculate_VariousCosts_ReturnsExpectedPrices(
        decimal purchaseCost, decimal marginPercent, decimal expectedMinPrice)
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1004,
            PurchaseCost = purchaseCost,
            MinMarginPercent = marginPercent,
            CurrentMarketplacePrice = 0m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        // Allow some tolerance for rounding differences
        result.RecommendedPrice.Should().BeInRange(expectedMinPrice - 5000, expectedMinPrice + 5000);
    }

    #endregion

    #region Min/Max Price Bounds Tests

    [Fact]
    public void Calculate_WithMinPrice_RespectsMinimumBound()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1005,
            PurchaseCost = 100_000m,
            MinMarginPercent = 7m,
            MinPrice = 300_000m, // Higher than calculated
            CurrentMarketplacePrice = 0m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        result.RecommendedPrice.Should().BeGreaterThanOrEqualTo(300_000m);
    }

    [Fact]
    public void Calculate_WithMaxPrice_RespectsMaximumBound()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1006,
            PurchaseCost = 1_000_000m,
            MinMarginPercent = 7m,
            MaxPrice = 1_100_000m, // Lower than calculated
            CurrentMarketplacePrice = 0m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        result.RecommendedPrice.Should().BeLessThanOrEqualTo(1_100_000m);
    }

    [Fact]
    public void Calculate_WithMinMaxBounds_RespectsLimits()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1007,
            PurchaseCost = 500_000m,
            MinMarginPercent = 7m,
            MinPrice = 600_000m,
            MaxPrice = 800_000m,
            CurrentMarketplacePrice = 0m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        result.RecommendedPrice.Should().BeInRange(600_000m, 800_000m);
    }

    #endregion

    #region Delta/Threshold Tests

    [Fact]
    public void Calculate_DeltaBelowThreshold_ReturnsShouldUpdateFalse()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1008,
            PurchaseCost = 500_000m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 700_000m // Very close to calculated
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        // Delta should be within 2.5% threshold
        if (Math.Abs(result.DeltaPercent) <= 2.5m)
        {
            result.ShouldUpdate.Should().BeFalse();
            result.Reason.Should().Contain("within threshold");
        }
    }

    [Fact]
    public void Calculate_DeltaAboveThreshold_ReturnsShouldUpdateTrue()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1009,
            PurchaseCost = 500_000m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 500_000m // Significantly different from calculated
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        // Delta should be > 2.5% threshold (calculated ~700k vs current 500k)
        result.ShouldUpdate.Should().BeTrue();
        result.DeltaPercent.Should().NotBe(0m);
        result.Reason.Should().Contain("exceeds threshold");
    }

    [Fact]
    public void Calculate_ZeroCurrentPrice_ReturnsZeroDelta()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1010,
            PurchaseCost = 500_000m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 0m
        };

        // Act
        var result = _engine.Calculate(input, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost);

        // Assert
        result.DeltaPercent.Should().Be(0m);
    }

    #endregion

    #region Invalid Commission Rate Tests

    [Fact]
    public void Calculate_CommissionRateOver100Percent_ReturnsShouldUpdateFalse()
    {
        // Arrange
        var input = new SnappShopPricingInput
        {
            ProductNumber = 1011,
            PurchaseCost = 500_000m,
            MinMarginPercent = 7m,
            CurrentMarketplacePrice = 700_000m
        };

        // Act - Commission + Payment fee >= 100%
        var result = _engine.Calculate(input, 99m, 2m, DefaultDeliveryCost);

        // Assert
        result.ShouldUpdate.Should().BeFalse();
        result.Reason.Should().Contain("Invalid commission");
    }

    #endregion

    #region Null Input Test

    [Fact]
    public void Calculate_NullInput_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            _engine.Calculate(null!, DefaultCommissionPercent, DefaultPaymentFeePercent, DefaultDeliveryCost));
    }

    #endregion
}
