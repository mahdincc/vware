using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Unit tests for BuyBoxFilter functionality in BuyBoxSelector.
/// Tests filtering by color, warranty, shipping, rating, and stock.
/// </summary>
public class BuyBoxFilterTests
{
    private readonly BuyBoxSelector _selector;

    public BuyBoxFilterTests()
    {
        _selector = new BuyBoxSelector(BuyBoxTestFixtures.DefaultConfig);
    }

    #region Color Filtering Tests

    [Fact]
    public void Filter_ByColorName_ReturnsOnlyMatchingColor()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioMultipleColors();
        var filter = new BuyBoxFilter { ColorName = "مشکی", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.ColorName.Should().Contain("مشکی"));
    }

    [Fact]
    public void Filter_ByColorValueId_ReturnsOnlyMatchingColorId()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioMultipleColors();
        var filter = new BuyBoxFilter { ColorValueId = "blue-001", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.ColorValueId.Should().Be("blue-001"));
    }

    [Fact]
    public void Filter_ColorValueIdTakesPrecedenceOverName()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "match-id",
                colorName: "آبی",
                colorValueId: "blue-001"),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "match-name-only",
                colorName: "مشکی",
                colorValueId: "black-001")
        };
        var filter = new BuyBoxFilter
        {
            ColorValueId = "blue-001",
            ColorName = "مشکی", // This should be ignored
            RequireInStock = true
        };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().HaveCount(1);
        result.MatchingOffers[0].VendorId.Should().Be("match-id");
    }

    [Fact]
    public void Filter_NoMatchingColor_ReturnsNoMatchingOffers()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioMultipleColors();
        var filter = new BuyBoxFilter { ColorName = "قرمز", RequireInStock = true }; // Red (not in offers)

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.Success.Should().BeFalse();
        result.Reason.Should().Be(BuyBoxSelectionReason.NoMatchingOffers);
    }

    #endregion

    #region Warranty Filtering Tests

    [Fact]
    public void Filter_ByWarrantyId_ReturnsOnlyMatchingWarranty()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentWarranties();
        var filter = new BuyBoxFilter { WarrantyId = "w-18", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.WarrantyId.Should().Be("w-18"));
    }

    [Fact]
    public void Filter_ByMinWarrantyMonths_ReturnsOffersWithSufficientWarranty()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentWarranties();
        var filter = new BuyBoxFilter { MinWarrantyMonths = 12, RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.WarrantyMonths.Should().BeGreaterThanOrEqualTo(12));
    }

    [Fact]
    public void Filter_MinWarrantyMonths_ExcludesLowerWarranties()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentWarranties();
        var filter = new BuyBoxFilter { MinWarrantyMonths = 12, RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().NotContain(o => o.WarrantyMonths < 12);
    }

    #endregion

    #region Shipping Filtering Tests

    [Fact]
    public void Filter_ByExpressShipping_ReturnsOnlyExpressOffers()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentShipping();
        var filter = new BuyBoxFilter { ShippingType = "express", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.HasExpressShipping.Should().BeTrue());
    }

    [Fact]
    public void Filter_ByStandardShipping_ReturnsStandardOffers()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentShipping();
        var filter = new BuyBoxFilter { ShippingType = "standard", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.HasStandardShipping.Should().BeTrue());
    }

    [Fact]
    public void Filter_RequireFbm_ReturnsOnlyFbmOffers()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentShipping();
        var filter = new BuyBoxFilter { RequireFbm = true, RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().AllSatisfy(o =>
            o.HasFbmShipping.Should().BeTrue());
    }

    [Theory]
    [InlineData("express")]
    [InlineData("Express")]
    [InlineData("EXPRESS")]
    public void Filter_ShippingTypeCaseInsensitive(string shippingType)
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioDifferentShipping();
        var filter = new BuyBoxFilter { ShippingType = shippingType, RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.Success.Should().BeTrue();
    }

    #endregion

    #region Vendor Rating Filtering Tests

    [Fact]
    public void Filter_ByMinVendorRate_ReturnsHighRatedOffers()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "excellent", vendorRate: "excellent", price: 1_000_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "very-good", vendorRate: "very-good", price: 900_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "good", vendorRate: "good", price: 800_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "average", vendorRate: "average", price: 700_000m)
        };
        var filter = new BuyBoxFilter { MinVendorRate = "good", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().NotContain(o => o.VendorRate == "average");
        result.MatchingOffers.Count.Should().Be(3);
    }

    [Fact]
    public void Filter_ExcellentRating_ReturnsOnlyExcellent()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "excellent", vendorRate: "excellent", price: 1_000_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "very-good", vendorRate: "very-good", price: 900_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "good", vendorRate: "good", price: 800_000m)
        };
        var filter = new BuyBoxFilter { MinVendorRate = "excellent", RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().HaveCount(1);
        result.MatchingOffers[0].VendorRate.Should().Be("excellent");
    }

    #endregion

    #region Stock Filtering Tests

    [Fact]
    public void Filter_RequireInStock_ExcludesOutOfStockOffers()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "in-stock", stock: 10),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "out-of-stock", stock: 0)
        };
        var filter = new BuyBoxFilter { RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().HaveCount(1);
        result.MatchingOffers[0].VendorId.Should().Be("in-stock");
    }

    [Fact]
    public void Filter_RequireInStockFalse_IncludesOutOfStockOffers()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "in-stock", stock: 10),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "out-of-stock", stock: 0)
        };
        var filter = new BuyBoxFilter { RequireInStock = false };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().HaveCount(2);
    }

    [Fact]
    public void Filter_DefaultBehaviorRequiresInStock()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "in-stock", stock: 10),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "out-of-stock", stock: 0)
        };

        // Act - No filter (null) should default to in-stock only
        var result = _selector.Select(offers, null);

        // Assert
        result.MatchingOffers.Should().HaveCount(1);
        result.MatchingOffers[0].VendorId.Should().Be("in-stock");
    }

    #endregion

    #region Exclude VWare Filtering Tests

    [Fact]
    public void Filter_ExcludeVWare_RemovesVWareOffer()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();
        var filter = new BuyBoxFilter { ExcludeVWare = true, RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().NotContain(o => o.IsVWare);
    }

    [Fact]
    public void Filter_ExcludeVWareFalse_IncludesVWareOffer()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();
        var filter = new BuyBoxFilter { ExcludeVWare = false, RequireInStock = true };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().Contain(o => o.IsVWare);
    }

    #endregion

    #region Combined Filters Tests

    [Fact]
    public void Filter_MultipleFilters_AppliesAllCriteria()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "match-all",
                colorName: "مشکی",
                vendorRate: "excellent",
                hasExpressShipping: true,
                warrantyMonths: 18,
                stock: 10),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "wrong-color",
                colorName: "آبی",
                vendorRate: "excellent",
                hasExpressShipping: true,
                warrantyMonths: 18,
                stock: 10),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "wrong-shipping",
                colorName: "مشکی",
                vendorRate: "excellent",
                hasExpressShipping: false,
                warrantyMonths: 18,
                stock: 10),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "out-of-stock",
                colorName: "مشکی",
                vendorRate: "excellent",
                hasExpressShipping: true,
                warrantyMonths: 18,
                stock: 0)
        };
        var filter = new BuyBoxFilter
        {
            ColorName = "مشکی",
            ShippingType = "express",
            MinVendorRate = "excellent",
            RequireInStock = true
        };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.MatchingOffers.Should().HaveCount(1);
        result.MatchingOffers[0].VendorId.Should().Be("match-all");
    }

    [Fact]
    public void Filter_AllFiltersNoMatch_ReturnsNoMatchingOffers()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareCanWin();
        var filter = new BuyBoxFilter
        {
            ColorName = "nonexistent-color",
            ShippingType = "express",
            MinVendorRate = "excellent",
            MinWarrantyMonths = 24,
            RequireInStock = true
        };

        // Act
        var result = _selector.Select(offers, filter);

        // Assert
        result.Success.Should().BeFalse();
        result.Reason.Should().Be(BuyBoxSelectionReason.NoMatchingOffers);
    }

    #endregion
}
