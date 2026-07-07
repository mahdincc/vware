using Domains.Models.Calculator;
using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Comprehensive tests for pricing formulas and profit calculations.
/// Validates the mathematical correctness of the pricing engine.
/// </summary>
public class PricingFormulaTests
{
    #region Formula Verification Tests

    /// <summary>
    /// Verifies the core pricing formula:
    /// MinPrice = (PurchaseCost × (1 + MinMargin)) / (1 - TotalFees) + DeliveryCost adjusted
    /// </summary>
    [Theory]
    [InlineData(100_000, 7.0, 2.15, 0.25, 150_000, 263_000)]
    [InlineData(500_000, 7.0, 2.15, 0.25, 150_000, 701_000)]
    [InlineData(1_000_000, 7.0, 2.15, 0.25, 150_000, 1_250_000)]
    [InlineData(5_000_000, 7.0, 2.15, 0.25, 150_000, 5_635_000)]
    [InlineData(10_000_000, 7.0, 2.15, 0.25, 150_000, 11_116_000)]
    public void PricingFormula_StandardCases_CalculatesCorrectly(
        decimal purchaseCost,
        decimal marginPercent,
        decimal commissionPercent,
        decimal infraFeePercent,
        decimal deliveryCost,
        decimal expectedMinPrice)
    {
        // Arrange
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = marginPercent,
            CommissionRate = commissionPercent,
            InfrastructureFeeRate = infraFeePercent,
            DeliveryCost = deliveryCost,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var result = service.CalculateMinProfitPrice(purchaseCost);

        // Assert
        result.Should().Be(expectedMinPrice);
    }

    [Fact]
    public void PricingFormula_ManualVerification_MatchesExpectation()
    {
        // This test manually walks through the formula for transparency

        // Given values
        var purchaseCost = 1_000_000m;
        var marginPercent = 7m;
        var commissionPercent = 2.15m;
        var infraFeePercent = 0.25m;
        var deliveryCost = 150_000m;

        // Step 1: Calculate margin multiplier
        var marginMultiplier = 1m + (marginPercent / 100m); // 1.07

        // Step 2: Calculate total fee rate
        var totalFeeRate = (commissionPercent + infraFeePercent) / 100m; // 0.024

        // Step 3: Apply margin to purchase cost
        var baseWithMargin = purchaseCost * marginMultiplier; // 1,070,000

        // Step 4: Add delivery cost
        var withDelivery = baseWithMargin + deliveryCost; // 1,220,000

        // Step 5: Adjust for fees
        var minPrice = withDelivery / (1m - totalFeeRate); // 1,220,000 / 0.976 = 1,250,000

        // Step 6: Round down to 1000
        var roundedMinPrice = Math.Floor(minPrice / 1000m) * 1000m; // 1,249,000

        // Verify
        var config = BuyBoxTestFixtures.DefaultConfig;
        var service = new BuyBoxPricingService(config);
        var result = service.CalculateMinProfitPrice(purchaseCost);

        result.Should().Be(roundedMinPrice);
    }

    #endregion

    #region Profit Margin Validation Tests

    [Theory]
    [InlineData(5.0)]
    [InlineData(7.0)]
    [InlineData(10.0)]
    [InlineData(15.0)]
    public void PricingFormula_VariousMargins_MaintainsMinimumProfit(decimal marginPercent)
    {
        // Arrange
        var purchaseCost = 1_000_000m;
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = marginPercent,
            CommissionRate = 2.15m,
            InfrastructureFeeRate = 0.25m,
            DeliveryCost = 150_000m,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var minPrice = service.CalculateMinProfitPrice(purchaseCost);

        // Assert - verify the margin is maintained
        // Profit = Price - Cost - Fees - Delivery
        var totalFeeRate = (config.CommissionRate + config.InfrastructureFeeRate) / 100m;
        var fees = minPrice * totalFeeRate;
        var profit = minPrice - purchaseCost - fees - config.DeliveryCost;
        var actualMarginPercent = (profit / purchaseCost) * 100m;

        // Due to rounding down, actual margin should be close to but potentially slightly below target
        actualMarginPercent.Should().BeGreaterThanOrEqualTo(marginPercent - 0.5m);
    }

    #endregion

    #region Commission Rate Impact Tests

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.15)]
    [InlineData(4.0)]
    [InlineData(8.0)]
    public void PricingFormula_VariousCommissionRates_CalculatesCorrectly(decimal commissionRate)
    {
        // Arrange
        var purchaseCost = 1_000_000m;
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7m,
            CommissionRate = commissionRate,
            InfrastructureFeeRate = 0.25m,
            DeliveryCost = 150_000m,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var minPrice = service.CalculateMinProfitPrice(purchaseCost);

        // Assert - Higher commission should result in higher min price
        minPrice.Should().BeGreaterThan(purchaseCost);

        // Verify mathematically
        var marginMultiplier = 1.07m;
        var totalFeeRate = (commissionRate + 0.25m) / 100m;
        var expectedMinPrice = Math.Floor(
            ((purchaseCost * marginMultiplier) + 150_000m) / (1m - totalFeeRate) / 1000m) * 1000m;

        minPrice.Should().Be(expectedMinPrice);
    }

    [Fact]
    public void PricingFormula_HigherCommission_ResultsInHigherMinPrice()
    {
        // Arrange
        var purchaseCost = 1_000_000m;
        var standardConfig = BuyBoxTestFixtures.DefaultConfig; // 2.15%
        var highCommissionConfig = BuyBoxTestFixtures.AccessoriesCategoryConfig; // 4%

        var standardService = new BuyBoxPricingService(standardConfig);
        var highCommissionService = new BuyBoxPricingService(highCommissionConfig);

        // Act
        var standardMinPrice = standardService.CalculateMinProfitPrice(purchaseCost);
        var highCommissionMinPrice = highCommissionService.CalculateMinProfitPrice(purchaseCost);

        // Assert
        highCommissionMinPrice.Should().BeGreaterThan(standardMinPrice);
    }

    #endregion

    #region Delivery Cost Impact Tests

    [Theory]
    [InlineData(0)]
    [InlineData(50_000)]
    [InlineData(150_000)]
    [InlineData(300_000)]
    public void PricingFormula_VariousDeliveryCosts_CalculatesCorrectly(decimal deliveryCost)
    {
        // Arrange
        var purchaseCost = 1_000_000m;
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7m,
            CommissionRate = 2.15m,
            InfrastructureFeeRate = 0.25m,
            DeliveryCost = deliveryCost,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var minPrice = service.CalculateMinProfitPrice(purchaseCost);

        // Assert - Min price should include delivery cost impact
        minPrice.Should().BeGreaterThan(purchaseCost + deliveryCost);
    }

    [Fact]
    public void PricingFormula_ZeroDeliveryCost_CalculatesCorrectly()
    {
        // Arrange
        var purchaseCost = 1_000_000m;
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7m,
            CommissionRate = 2.15m,
            InfrastructureFeeRate = 0.25m,
            DeliveryCost = 0m,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var minPrice = service.CalculateMinProfitPrice(purchaseCost);

        // Assert
        // (1,000,000 * 1.07) / 0.976 = 1,096,311.47 → 1,096,000
        minPrice.Should().Be(1_096_000m);
    }

    #endregion

    #region Undercut Strategy Tests

    [Theory]
    [InlineData(500_000, 5_000, 495_000)]
    [InlineData(1_000_000, 5_000, 995_000)]
    [InlineData(10_000_000, 5_000, 9_995_000)]
    public void UndercutStrategy_StandardCases_ReducesByUndercutAmount(
        decimal buyBoxPrice, decimal undercutAmount, decimal expectedRecommended)
    {
        // Arrange
        var config = new BuyBoxConfiguration
        {
            UndercutAmount = undercutAmount,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var result = service.CalculateRecommendedPrice(buyBoxPrice);

        // Assert
        result.Should().Be(expectedRecommended);
    }

    [Fact]
    public void UndercutStrategy_WhenBelowMinProfit_ReturnsMinProfit()
    {
        // Arrange
        var config = BuyBoxTestFixtures.DefaultConfig;
        var service = new BuyBoxPricingService(config);
        var buyBoxPrice = 200_000m;
        var minProfitPrice = 300_000m;

        // Act
        var result = service.CalculateRecommendedPrice(buyBoxPrice, minProfitPrice);

        // Assert
        result.Should().Be(minProfitPrice);
    }

    [Fact]
    public void UndercutStrategy_ExactlyAtMinProfit_ReturnsMinProfit()
    {
        // Arrange
        var config = BuyBoxTestFixtures.DefaultConfig;
        var service = new BuyBoxPricingService(config);
        var minProfitPrice = 500_000m;
        var buyBoxPrice = minProfitPrice + config.UndercutAmount; // 505,000

        // Act
        var result = service.CalculateRecommendedPrice(buyBoxPrice, minProfitPrice);

        // Assert
        result.Should().Be(minProfitPrice);
    }

    #endregion

    #region Rounding Tests

    [Theory]
    [InlineData(1_234_567, 1_000, 1_234_000)]
    [InlineData(1_234_567, 10_000, 1_230_000)]
    [InlineData(1_234_567, 100, 1_234_500)]
    [InlineData(1_234_567, 1, 1_234_567)]
    public void Rounding_VariousUnits_RoundsCorrectly(
        decimal price, decimal roundUnit, decimal expectedRounded)
    {
        // Arrange
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 0m,
            CommissionRate = 0m,
            InfrastructureFeeRate = 0m,
            DeliveryCost = 0m,
            RoundPriceUnit = roundUnit,
            UndercutAmount = 0m
        };
        var service = new BuyBoxPricingService(config);

        // Act - Use CalculateRecommendedPrice to test rounding
        var result = service.CalculateRecommendedPrice(price);

        // Assert
        result.Should().Be(expectedRounded);
    }

    [Fact]
    public void Rounding_ZeroRoundUnit_NoRounding()
    {
        // Arrange
        var config = BuyBoxTestFixtures.NoRoundingConfig;
        var service = new BuyBoxPricingService(config);
        var buyBoxPrice = 1_234_567m;

        // Act
        var result = service.CalculateRecommendedPrice(buyBoxPrice);

        // Assert - No rounding applied, just undercut
        result.Should().Be(buyBoxPrice - config.UndercutAmount);
    }

    #endregion

    #region Category-Specific Pricing Tests

    [Fact]
    public void CategoryPricing_MobileCategory_UsesLowerRates()
    {
        // Arrange
        var purchaseCost = 10_000_000m; // 10M Toman mobile

        var standardConfig = BuyBoxTestFixtures.DefaultConfig;
        var mobileConfig = BuyBoxTestFixtures.MobileCategoryConfig;

        var standardService = new BuyBoxPricingService(standardConfig);
        var mobileService = new BuyBoxPricingService(mobileConfig);

        // Act
        var standardMinPrice = standardService.CalculateMinProfitPrice(purchaseCost);
        var mobileMinPrice = mobileService.CalculateMinProfitPrice(purchaseCost);

        // Assert - Mobile should have lower min price due to lower fees
        mobileMinPrice.Should().BeLessThan(standardMinPrice);
    }

    [Fact]
    public void CategoryPricing_WithProfile_OverridesDefaultConfig()
    {
        // Arrange
        var purchaseCost = 1_000_000m;
        var service = new BuyBoxPricingService(BuyBoxTestFixtures.DefaultConfig);

        var mobileProfile = new CategoryPricingProfile
        {
            CategoryKey = "mobile",
            CommissionRate = 2.0m,
            InfrastructureFeeRate = 0.15m,
            MinMarginPercent = 5m // Lower margin for competitive pricing
        };

        // Act
        var defaultMinPrice = service.CalculateMinProfitPrice(purchaseCost);
        var profileMinPrice = service.CalculateMinProfitPrice(purchaseCost, mobileProfile);

        // Assert
        profileMinPrice.Should().BeLessThan(defaultMinPrice);
    }

    #endregion

    #region Edge Cases

    [Fact]
    public void PricingFormula_VerySmallPurchaseCost_HandlesCorrectly()
    {
        // Arrange
        var purchaseCost = 100m; // 100 Toman (very small)
        var service = new BuyBoxPricingService(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var minPrice = service.CalculateMinProfitPrice(purchaseCost);

        // Assert - Should still be valid and include delivery cost
        minPrice.Should().BeGreaterThan(BuyBoxTestFixtures.DefaultConfig.DeliveryCost);
    }

    [Fact]
    public void PricingFormula_VeryLargePurchaseCost_NoOverflow()
    {
        // Arrange
        var purchaseCost = 1_000_000_000m; // 1 Billion Toman
        var service = new BuyBoxPricingService(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var minPrice = service.CalculateMinProfitPrice(purchaseCost);

        // Assert
        minPrice.Should().BeGreaterThan(purchaseCost);
        minPrice.Should().BeLessThan(decimal.MaxValue);
    }

    [Fact]
    public void PricingFormula_TotalFeeRateAt99Percent_CalculatesLargeMinPrice()
    {
        // Arrange
        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7m,
            CommissionRate = 98m, // 98%
            InfrastructureFeeRate = 1m, // 1% - total 99%
            DeliveryCost = 150_000m,
            RoundPriceUnit = 1_000m
        };
        var service = new BuyBoxPricingService(config);

        // Act
        var minPrice = service.CalculateMinProfitPrice(100_000m);

        // Assert - With 99% fees, min price should be 100x the base
        minPrice.Should().BeGreaterThan(10_000_000m);
    }

    #endregion
}
