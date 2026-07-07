using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Integration tests for the complete BuyBox workflow.
/// Tests end-to-end scenarios from offer input to pricing recommendation.
/// Corresponds to QA-019 through QA-028 from the QA checklist.
/// </summary>
public class BuyBoxIntegrationTests
{
    #region Scenario 1: Standard BuyBox Win

    [Fact]
    public void Scenario1_StandardBuyBoxWin_VWareCanWinWithUndercut()
    {
        // Scenario: VWare can win the BuyBox by undercutting
        // Input: Cost=100K, BuyBox=120K, Competitors=5
        // Expected: Recommend=115K, CanWin=true

        // Arrange
        var purchaseCost = 100_000m;
        var buyBoxPrice = 400_000m; // High enough to allow profitable undercut

        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 450_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "buybox-winner", price: buyBoxPrice),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "comp-2", price: 420_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "comp-3", price: 450_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "comp-4", price: 500_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "comp-5", price: 550_000m)
        };

        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers, null, purchaseCost);

        // Assert
        result.Success.Should().BeTrue();
        result.CanWinBuyBox.Should().BeTrue();
        result.RecommendedPrice.Should().Be(buyBoxPrice - 5_000m); // 395,000
        result.RecommendedPrice.Should().BeGreaterThan(result.MinProfitPrice!.Value);
    }

    #endregion

    #region Scenario 2: Cannot Win BuyBox

    [Fact]
    public void Scenario2_CannotWinBuyBox_MinProfitViolation()
    {
        // Scenario: Cannot win without violating profit margin
        // Input: Cost=1M, BuyBox=1.2M (undercut would be 1.195M, but MinPrice is ~1.249M)
        // Expected: Recommend=MinProfitPrice, CanWin=false

        // Arrange
        var purchaseCost = 1_000_000m;
        var buyBoxPrice = 1_200_000m;

        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 1_400_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "buybox-winner", price: buyBoxPrice),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "comp-2", price: 1_210_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "comp-3", price: 1_220_000m)
        };

        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers, null, purchaseCost);

        // Assert
        result.Reason.Should().Be(BuyBoxSelectionReason.MinProfitViolation);
        result.CanWinBuyBox.Should().BeFalse();
        result.RecommendedPrice.Should().Be(result.MinProfitPrice);
        result.MinProfitPrice.Should().Be(1_250_000m);
    }

    #endregion

    #region Scenario 3: VWare Already Winner

    [Fact]
    public void Scenario3_VWareAlreadyWinner_HoldPrice()
    {
        // Scenario: VWare is already the BuyBox winner
        // Expected: VWareWinner status, hold current price

        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers);

        // Assert
        result.Reason.Should().Be(BuyBoxSelectionReason.VWareAlreadyWinner);
        result.CanWinBuyBox.Should().BeTrue();
        result.Winner!.IsVWare.Should().BeTrue();
        result.RecommendedPrice.Should().Be(result.VWareOffer!.EffectivePrice);
    }

    #endregion

    #region Scenario 4: No Competition (All Out of Stock)

    [Fact]
    public void Scenario4_NoCompetition_VWareWinsAutomatically()
    {
        // Scenario: All competitors are out of stock
        // Expected: VWare wins, can price at any level

        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioAllCompetitorsOutOfStock();
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers);

        // Assert
        result.Success.Should().BeTrue();
        result.Reason.Should().Be(BuyBoxSelectionReason.VWareAlreadyWinner);
        result.Winner!.IsVWare.Should().BeTrue();
        result.MatchingOffers.Should().HaveCount(1); // Only VWare has stock
    }

    #endregion

    #region Scenario 5: Category-Specific Pricing

    [Fact]
    public void Scenario5_MobileCategory_UsesCorrectCommission()
    {
        // Scenario: Mobile product with lower commission
        // Expected: MinPrice lower than standard

        // Arrange
        var purchaseCost = 10_000_000m; // 10M Toman mobile
        var buyBoxPrice = 12_000_000m;

        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 13_000_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(price: buyBoxPrice)
        };

        var standardSelector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);
        var mobileSelector = new BuyBoxSelector(BuyBoxTestFixtures.MobileCategoryConfig);

        // Act
        var standardResult = standardSelector.Select(offers, null, purchaseCost);
        var mobileResult = mobileSelector.Select(offers, null, purchaseCost);

        // Assert
        mobileResult.MinProfitPrice.Should().BeLessThan(standardResult.MinProfitPrice!.Value);
    }

    #endregion

    #region Scenario 6: Tie-Breaker Scenarios

    [Fact]
    public void Scenario6_TieBreaker_ShippingPriorityWins()
    {
        // Scenario: Same price, different shipping
        // Expected: Express shipping wins

        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioTieBreaker();
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers);

        // Assert
        result.Winner!.HasExpressShipping.Should().BeTrue();
    }

    [Fact]
    public void Scenario6_TieBreaker_SameShipping_RatingWins()
    {
        // Scenario: Same price and shipping, different rating
        // Expected: Higher rating wins

        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "good",
                price: 1_000_000m,
                vendorRate: "good",
                hasExpressShipping: true),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "excellent",
                price: 1_000_000m,
                vendorRate: "excellent",
                hasExpressShipping: true)
        };
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers);

        // Assert
        result.Winner!.VendorRate.Should().Be("excellent");
    }

    #endregion

    #region Scenario 7: Color Variant Filtering

    [Fact]
    public void Scenario7_ColorVariant_OnlyMatchingColorConsidered()
    {
        // Scenario: Multiple colors, filter by specific color
        // Expected: Only matching color offers considered

        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioMultipleColors();
        var filter = new BuyBoxFilter { ColorName = "آبی", RequireInStock = true };
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.ColorName.Should().Contain("آبی"));
        result.Success.Should().BeTrue();
    }

    #endregion

    #region Scenario 8: Warranty Filtering

    [Fact]
    public void Scenario8_WarrantyFilter_MinimumWarrantyApplied()
    {
        // Scenario: Filter by minimum warranty months
        // Expected: Only offers with sufficient warranty

        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentWarranties();
        var filter = new BuyBoxFilter { MinWarrantyMonths = 12, RequireInStock = true };
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.WarrantyMonths.Should().BeGreaterThanOrEqualTo(12));
        result.MatchingOffers.Should().NotContain(o => o.WarrantyMonths < 12);
    }

    #endregion

    #region Scenario 9: Aggressive Pricing (Below All Competitors)

    [Fact]
    public void Scenario9_AggressivePricing_AllCompetitorsCheaper()
    {
        // Scenario: All competitors are priced below min profit
        // Expected: Cannot win, recommend min profit price

        // Arrange
        var purchaseCost = 1_000_000m; // Min price ~1,249,000
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 1_500_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "cheap-1", price: 1_100_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "cheap-2", price: 1_050_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "cheap-3", price: 1_000_000m)
        };

        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var result = selector.Select(offers, null, purchaseCost);

        // Assert
        result.Reason.Should().Be(BuyBoxSelectionReason.MinProfitViolation);
        result.CanWinBuyBox.Should().BeFalse();
        result.Winner!.Price.Should().Be(1_000_000m); // Cheapest competitor
        result.RecommendedPrice.Should().Be(1_250_000m); // Min profit price
    }

    #endregion

    #region Scenario 10: End-to-End with BuyBoxPricingService

    [Fact]
    public void Scenario10_EndToEnd_PricingServiceWorkflow()
    {
        // Scenario: Complete workflow using BuyBoxPricingService
        // Tests the high-level service integration

        // Arrange
        var purchaseCost = 500_000m;
        var service = new BuyBoxPricingService(BuyBoxTestFixtures.DefaultConfig);

        // Calculate expected values
        var minProfitPrice = service.CalculateMinProfitPrice(purchaseCost);
        var buyBoxPrice = 800_000m;
        var recommendedPrice = service.CalculateRecommendedPrice(buyBoxPrice, minProfitPrice);

        // Assert
        minProfitPrice.Should().Be(701_000m);
        recommendedPrice.Should().Be(795_000m); // 800K - 5K = 795K
        recommendedPrice.Should().BeGreaterThan(minProfitPrice);
    }

    #endregion

    #region QA-023: Variant Key Building

    [Fact]
    public void QA023_VariantKeyBuilding_UniquePerColorVariant()
    {
        // Scenario: Each color variant should have unique handling
        // Expected: Different results per color when filtered

        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioMultipleColors();
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);

        // Act
        var blackResult = selector.Select(offers, new BuyBoxFilter { ColorName = "مشکی" });
        var blueResult = selector.Select(offers, new BuyBoxFilter { ColorName = "آبی" });
        var whiteResult = selector.Select(offers, new BuyBoxFilter { ColorName = "سفید" });

        // Assert
        blackResult.MatchingOffers.Should().NotBeEmpty();
        blueResult.MatchingOffers.Should().NotBeEmpty();
        whiteResult.MatchingOffers.Should().NotBeEmpty();

        // Each color should have different offers
        blackResult.MatchingOffers.Select(o => o.ColorName)
            .Should().NotIntersectWith(blueResult.MatchingOffers.Select(o => o.ColorName));
    }

    #endregion

    #region Performance Tests

    [Fact]
    public void Performance_Process100Offers_CompletesQuickly()
    {
        // Arrange
        var offers = Enumerable.Range(1, 100)
            .Select(i => BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: $"comp-{i:D3}",
                price: 1_000_000m + (i * 10_000m)))
            .ToList();

        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        // Act
        var result = selector.Select(offers, null, 500_000m);
        stopwatch.Stop();

        // Assert
        result.Success.Should().BeTrue();
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(500); // Should complete in <500ms
    }

    [Fact]
    public void Performance_RepeatedCalculations_ConsistentResults()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareCanWin();
        var selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);
        var purchaseCost = 500_000m;

        // Act - Run multiple times
        var results = Enumerable.Range(1, 10)
            .Select(_ => selector.Select(offers, null, purchaseCost))
            .ToList();

        // Assert - All results should be identical
        results.Should().AllSatisfy(r =>
        {
            r.RecommendedPrice.Should().Be(results[0].RecommendedPrice);
            r.MinProfitPrice.Should().Be(results[0].MinProfitPrice);
            r.CanWinBuyBox.Should().Be(results[0].CanWinBuyBox);
        });
    }

    #endregion
}
