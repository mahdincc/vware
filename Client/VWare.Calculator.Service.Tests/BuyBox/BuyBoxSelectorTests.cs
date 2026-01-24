using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Unit tests for BuyBoxSelector - the core Buy Box selection engine.
/// Tests QA-001 through QA-018 from the QA checklist.
/// </summary>
public class BuyBoxSelectorTests
{
    private readonly BuyBoxSelector _selector;
    private readonly BuyBoxConfiguration _config;

    public BuyBoxSelectorTests()
    {
        _config = BuyBoxTestFixtures.DefaultConfig;
        _selector = new BuyBoxSelector(_config);
    }

    #region QA-001: MinPrice Calculation with Standard Values

    [Fact]
    public void QA001_CalculateMinProfitPrice_WithStandardValues_ReturnsCorrectMinPrice()
    {
        // Arrange
        var purchaseCost = 100_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 500_000m)
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        // Formula: (100000 * 1.07 + 150000) / (1 - 0.024) = 263,319.67 → 263,000
        result.MinProfitPrice.Should().Be(263_000m);
    }

    [Theory]
    [InlineData(100_000, 263_000)]   // Low cost
    [InlineData(500_000, 701_000)]   // Medium cost
    [InlineData(1_000_000, 1_250_000)] // High cost (actual rounding)
    public void QA001_CalculateMinProfitPrice_VariousCosts_ReturnsCorrectValues(
        decimal purchaseCost, decimal expectedMinPrice)
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 5_000_000m)
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        result.MinProfitPrice.Should().Be(expectedMinPrice);
    }

    #endregion

    #region QA-002: Category-Specific Commission

    [Fact]
    public void QA002_CalculateMinProfitPrice_WithMobileCategory_UsesLowerCommission()
    {
        // Arrange
        var mobileConfig = BuyBoxTestFixtures.MobileCategoryConfig;
        var selector = new BuyBoxSelector(mobileConfig);
        var purchaseCost = 100_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 500_000m)
        };

        // Act
        var result = selector.Select(offers, null, purchaseCost);

        // Assert
        // Mobile: CommissionRate=2.0%, InfraFee=0.15%, Total=2.15%
        // (100000 * 1.07 + 150000) / (1 - 0.0215) = 262,627.78 → 262,000
        result.MinProfitPrice.Should().Be(262_000m);
    }

    [Fact]
    public void QA002_CalculateMinProfitPrice_WithHigherCommission_ReturnsHigherMinPrice()
    {
        // Arrange
        var accessoriesConfig = BuyBoxTestFixtures.AccessoriesCategoryConfig;
        var selector = new BuyBoxSelector(accessoriesConfig);
        var purchaseCost = 100_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 500_000m)
        };

        // Act
        var result = selector.Select(offers, null, purchaseCost);

        // Assert
        // Accessories: CommissionRate=4.0%, InfraFee=0.15%, Total=4.15%
        // (100000 * 1.07 + 150000) / (1 - 0.0415) = 268,486.84 → 268,000
        result.MinProfitPrice.Should().Be(268_000m);
    }

    #endregion

    #region QA-003: BuyBox Winner Detection (Lowest Price)

    [Fact]
    public void QA003_Select_WithMultipleOffers_ReturnsLowestPriceAsWinner()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateCompetitorOffersWithPrices(
            1_200_000m, 1_000_000m, 1_500_000m, 1_100_000m);

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Success.Should().BeTrue();
        result.Winner.Should().NotBeNull();
        result.Winner!.Price.Should().Be(1_000_000m);
        result.WinningPrice.Should().Be(1_000_000m);
    }

    [Fact]
    public void QA003_Select_WithSpecialPrice_UsesEffectivePrice()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "normal",
                price: 1_000_000m,
                specialPrice: null),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "discounted",
                price: 1_200_000m,
                specialPrice: 950_000m) // Lower effective price
        };

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Winner!.VendorId.Should().Be("discounted");
        result.WinningPrice.Should().Be(950_000m);
    }

    #endregion

    #region QA-006 & QA-007: VWare Offer Identification

    [Fact]
    public void QA006_Select_IdentifiesVWareOfferById()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.VWareOffer.Should().NotBeNull();
        result.VWareOffer!.IsVWare.Should().BeTrue();
    }

    [Fact]
    public void QA007_Select_VWareAlreadyWinner_ReturnsCorrectStatus()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Reason.Should().Be(BuyBoxSelectionReason.VWareAlreadyWinner);
        result.CanWinBuyBox.Should().BeTrue();
        result.Winner!.IsVWare.Should().BeTrue();
    }

    #endregion

    #region QA-008: Recommended Price Above MinPrice

    [Fact]
    public void QA008_Select_NeverRecommendsBelow_MinProfitPrice()
    {
        // Arrange
        // With 1M purchase cost, min price is ~1,249,000
        var purchaseCost = 1_000_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 1_400_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_200_000m) // Below min profit
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        result.RecommendedPrice.Should().BeGreaterThanOrEqualTo(result.MinProfitPrice!.Value);
    }

    [Fact]
    public void QA008_Select_WhenUndercutWouldViolateMargin_ReturnsMinProfitViolation()
    {
        // Arrange
        var purchaseCost = 1_000_000m; // Min price ~1,249,000
        var offers = BuyBoxTestFixtures.CreateScenarioCannotWin(buyBoxPrice: 1_200_000m);

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        result.Reason.Should().Be(BuyBoxSelectionReason.MinProfitViolation);
        result.CanWinBuyBox.Should().BeFalse();
        result.RecommendedPrice.Should().Be(result.MinProfitPrice);
    }

    #endregion

    #region QA-009: Undercut Calculation

    [Fact]
    public void QA009_Select_UndercutsBy5000Toman()
    {
        // Arrange
        var purchaseCost = 100_000m; // Min price ~263,000
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 500_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 400_000m) // BuyBox at 400K
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        // Recommended: 400,000 - 5,000 = 395,000
        result.RecommendedPrice.Should().Be(395_000m);
    }

    #endregion

    #region QA-010: Price Rounding

    [Fact]
    public void QA010_Select_RoundsToNearest1000()
    {
        // Arrange
        var purchaseCost = 123_456m; // Odd number to test rounding
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 500_000m)
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        // Min price should be rounded to nearest 1000
        (result.MinProfitPrice % 1000).Should().Be(0);
    }

    [Fact]
    public void QA010_Select_WithNoRoundingConfig_ReturnsExactValue()
    {
        // Arrange
        var noRoundConfig = BuyBoxTestFixtures.NoRoundingConfig;
        var selector = new BuyBoxSelector(noRoundConfig);
        var purchaseCost = 123_456m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 500_000m)
        };

        // Act
        var result = selector.Select(offers, null, purchaseCost);

        // Assert
        // Without rounding, should have decimal places
        result.MinProfitPrice.Should().NotBe(Math.Floor(result.MinProfitPrice!.Value / 1000) * 1000);
    }

    #endregion

    #region QA-011: No Competitors In Stock

    [Fact]
    public void QA011_Select_AllCompetitorsOutOfStock_VWareWinsAutomatically()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioAllCompetitorsOutOfStock();

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Success.Should().BeTrue();
        result.Reason.Should().Be(BuyBoxSelectionReason.VWareAlreadyWinner);
        result.Winner!.IsVWare.Should().BeTrue();
    }

    #endregion

    #region QA-012: All Competitors Cheaper Than MinPrice

    [Fact]
    public void QA012_Select_AllCompetitorsCheaperThanMinPrice_ReturnsMinProfitViolation()
    {
        // Arrange
        var purchaseCost = 1_000_000m; // Min price ~1,249,000
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 1_400_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "cheap-1", price: 1_100_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "cheap-2", price: 1_150_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "cheap-3", price: 1_200_000m)
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost);

        // Assert
        result.Reason.Should().Be(BuyBoxSelectionReason.MinProfitViolation);
        result.CanWinBuyBox.Should().BeFalse();
    }

    #endregion

    #region QA-013: VWare Already Winner

    [Fact]
    public void QA013_Select_VWareIsLowestPrice_ReturnsVWareAlreadyWinner()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Success.Should().BeTrue();
        result.Reason.Should().Be(BuyBoxSelectionReason.VWareAlreadyWinner);
        result.RecommendedPrice.Should().Be(result.VWareOffer!.EffectivePrice);
    }

    #endregion

    #region QA-014: Tie-Breaker (Same Price)

    [Fact]
    public void QA014_Select_SamePriceDifferentShipping_SelectsByShippingPriority()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioTieBreaker();

        // Act
        var result = _selector.Select(offers);

        // Assert
        // Express shipping should win tie-breaker
        result.Winner!.VendorId.Should().Be("comp-002"); // Express Seller
    }

    [Fact]
    public void QA014_Select_SamePriceSameShipping_SelectsByRating()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "good-rating",
                price: 1_000_000m,
                vendorRate: "good",
                hasExpressShipping: true),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "excellent-rating",
                price: 1_000_000m,
                vendorRate: "excellent",
                hasExpressShipping: true)
        };

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Winner!.VendorId.Should().Be("excellent-rating");
    }

    #endregion

    #region QA-015: Missing Color Variant

    [Fact]
    public void QA015_Select_WithNullColorFilter_HandlesGracefully()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(colorName: null, colorValueId: null)
        };
        var filter = new BuyBoxFilter { ColorName = "مشکی" };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.Success.Should().BeFalse();
        result.Reason.Should().Be(BuyBoxSelectionReason.NoMatchingOffers);
    }

    #endregion

    #region QA-016 & QA-017: Invalid Purchase Cost

    [Fact]
    public void QA016_Select_ZeroPurchaseCost_ReturnsZeroMinPrice()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 100_000m)
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost: 0m);

        // Assert
        result.MinProfitPrice.Should().Be(0m);
    }

    [Fact]
    public void QA017_Select_NegativePurchaseCost_ReturnsZeroMinPrice()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 100_000m)
        };

        // Act
        var result = _selector.Select(offers, null, purchaseCost: -50_000m);

        // Assert
        result.MinProfitPrice.Should().Be(0m);
    }

    #endregion

    #region QA-018: Invalid Commission Rate

    [Fact]
    public void QA018_Select_CommissionRate100Percent_ReturnsMaxValue()
    {
        // Arrange
        var invalidConfig = new BuyBoxConfiguration
        {
            CommissionRate = 100m, // 100%
            InfrastructureFeeRate = 0m,
            MinimumProfitPercentage = 7m,
            DeliveryCost = 150_000m,
            RoundPriceUnit = 1_000m
        };
        var selector = new BuyBoxSelector(invalidConfig);
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m)
        };

        // Act
        var result = selector.Select(offers, null, purchaseCost: 100_000m);

        // Assert
        result.MinProfitPrice.Should().Be(decimal.MaxValue);
    }

    #endregion

    #region Additional Selection Tests

    [Fact]
    public void Select_NoOffers_ReturnsFailure()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>();

        // Act
        var result = _selector.Select(offers);

        // Assert
        result.Success.Should().BeFalse();
        result.Reason.Should().Be(BuyBoxSelectionReason.NoOffers);
    }

    [Fact]
    public void Select_NullOffers_ReturnsFailure()
    {
        // Act
        var result = _selector.Select(null!);

        // Assert
        result.Success.Should().BeFalse();
        result.Reason.Should().Be(BuyBoxSelectionReason.NoOffers);
    }

    [Fact]
    public void Select_WithFilter_ReturnsCorrectCounts()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioMultipleColors();
        var filter = BuyBoxTestFixtures.BlackColorFilter;

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.TotalOffersCount.Should().BeLessThan(offers.Count);
        result.FilteredOffersCount.Should().Be(result.MatchingOffers.Count);
    }

    #endregion
}
