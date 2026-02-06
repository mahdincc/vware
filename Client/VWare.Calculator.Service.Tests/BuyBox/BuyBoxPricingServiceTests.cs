using Domains.Models.Calculator;
using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Unit tests for BuyBoxPricingService - high-level pricing service.
/// Tests the integration between API parsing, selection, and pricing calculation.
/// </summary>
public class BuyBoxPricingServiceTests
{
    private readonly BuyBoxPricingService _service;
    private readonly BuyBoxConfiguration _config;

    public BuyBoxPricingServiceTests()
    {
        _config = BuyBoxTestFixtures.DefaultConfig;
        _service = new BuyBoxPricingService(_config);
    }

    #region CalculateMinProfitPrice Tests

    [Fact]
    public void CalculateMinProfitPrice_StandardCost_ReturnsCorrectValue()
    {
        // Arrange
        var purchaseCost = 100_000m;

        // Act
        var result = _service.CalculateMinProfitPrice(purchaseCost);

        // Assert
        // (100000 * 1.07 + 150000) / (1 - 0.024) = 263,319.67 → 263,000
        result.Should().Be(263_000m);
    }

    [Fact]
    public void CalculateMinProfitPrice_WithCategoryProfile_UsesProfileRates()
    {
        // Arrange
        var purchaseCost = 100_000m;
        var mobileProfile = new CategoryPricingProfile
        {
            CategoryKey = "mobile",
            CategoryName = "Mobile",
            CommissionRate = 2.00m,
            InfrastructureFeeRate = 0.15m,
            MinMarginPercent = 7m
        };

        // Act
        var result = _service.CalculateMinProfitPrice(purchaseCost, mobileProfile);

        // Assert
        // Mobile rates: (100000 * 1.07 + 150000) / (1 - 0.0215) = 262,627.78 → 262,000
        result.Should().Be(262_000m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void CalculateMinProfitPrice_ZeroOrNegativeCost_ReturnsZero(decimal cost)
    {
        // Act
        var result = _service.CalculateMinProfitPrice(cost);

        // Assert
        result.Should().Be(0m);
    }

    [Theory]
    [InlineData(100_000, 263_000)]
    [InlineData(500_000, 701_000)]
    [InlineData(1_000_000, 1_250_000)]
    [InlineData(5_000_000, 5_635_000)]
    [InlineData(10_000_000, 11_116_000)]
    public void CalculateMinProfitPrice_VariousCosts_ReturnsExpectedValues(
        decimal purchaseCost, decimal expectedMinPrice)
    {
        // Act
        var result = _service.CalculateMinProfitPrice(purchaseCost);

        // Assert
        result.Should().Be(expectedMinPrice);
    }

    #endregion

    #region CalculateRecommendedPrice Tests

    [Fact]
    public void CalculateRecommendedPrice_NormalCase_UndercutsBy5000()
    {
        // Arrange
        var buyBoxPrice = 500_000m;

        // Act
        var result = _service.CalculateRecommendedPrice(buyBoxPrice);

        // Assert
        result.Should().Be(495_000m);
    }

    [Fact]
    public void CalculateRecommendedPrice_WhenBelowMinProfit_ReturnsMinProfit()
    {
        // Arrange
        var buyBoxPrice = 200_000m;
        var minProfitPrice = 250_000m;

        // Act
        var result = _service.CalculateRecommendedPrice(buyBoxPrice, minProfitPrice);

        // Assert
        result.Should().Be(250_000m);
    }

    [Fact]
    public void CalculateRecommendedPrice_WhenUndercutIsZeroOrNegative_ReturnsMinProfitOrBuyBox()
    {
        // Arrange
        var buyBoxPrice = 3_000m; // Too low to undercut
        var minProfitPrice = 100_000m;

        // Act
        var result = _service.CalculateRecommendedPrice(buyBoxPrice, minProfitPrice);

        // Assert
        result.Should().Be(minProfitPrice);
    }

    [Fact]
    public void CalculateRecommendedPrice_RoundsToNearest1000()
    {
        // Arrange
        var buyBoxPrice = 543_210m;

        // Act
        var result = _service.CalculateRecommendedPrice(buyBoxPrice);

        // Assert
        // 543,210 - 5,000 = 538,210 → rounded to 538,000
        result.Should().Be(538_000m);
    }

    #endregion

    #region Configuration Tests

    [Fact]
    public void Configuration_ReturnsCorrectSettings()
    {
        // Act
        var config = _service.Configuration;

        // Assert
        config.MinimumProfitPercentage.Should().Be(7m);
        config.CommissionRate.Should().Be(2.15m);
        config.InfrastructureFeeRate.Should().Be(0.25m);
        config.DeliveryCost.Should().Be(150_000m);
        config.UndercutAmount.Should().Be(5_000m);
        config.RoundPriceUnit.Should().Be(1_000m);
    }

    #endregion

    #region Edge Cases

    [Fact]
    public void CalculateMinProfitPrice_VeryLargeCost_HandlesWithoutOverflow()
    {
        // Arrange
        var largeCost = 100_000_000m; // 100M Toman

        // Act
        var result = _service.CalculateMinProfitPrice(largeCost);

        // Assert
        result.Should().BeGreaterThan(0);
        result.Should().BeLessThan(decimal.MaxValue);
    }

    [Fact]
    public void CalculateMinProfitPrice_SmallCost_ReturnsReasonableValue()
    {
        // Arrange
        var smallCost = 1_000m; // 1K Toman

        // Act
        var result = _service.CalculateMinProfitPrice(smallCost);

        // Assert
        // Even with small cost, delivery should be included
        result.Should().BeGreaterThan(150_000m); // At least delivery cost
    }

    #endregion
}
