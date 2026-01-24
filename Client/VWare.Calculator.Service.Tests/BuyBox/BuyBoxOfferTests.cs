using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Unit tests for BuyBoxOffer model - computed properties and behavior.
/// </summary>
public class BuyBoxOfferTests
{
    #region EffectivePrice Tests

    [Fact]
    public void EffectivePrice_NoSpecialPrice_ReturnsBasePrice()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            price: 1_000_000m,
            specialPrice: null);

        // Act & Assert
        offer.EffectivePrice.Should().Be(1_000_000m);
    }

    [Fact]
    public void EffectivePrice_WithSpecialPrice_ReturnsSpecialPrice()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            price: 1_000_000m,
            specialPrice: 900_000m);

        // Act & Assert
        offer.EffectivePrice.Should().Be(900_000m);
    }

    [Fact]
    public void EffectivePrice_SpecialPriceIsZero_ReturnsBasePrice()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            price: 1_000_000m,
            specialPrice: 0m);

        // Act & Assert
        offer.EffectivePrice.Should().Be(1_000_000m);
    }

    [Fact]
    public void EffectivePrice_SpecialPriceHigherThanBase_StillReturnsSpecialPrice()
    {
        // Arrange (edge case - shouldn't happen but test behavior)
        var offer = new BuyBoxOffer
        {
            Price = 900_000m,
            SpecialPrice = 1_000_000m // Higher than base
        };

        // Act & Assert
        offer.EffectivePrice.Should().Be(1_000_000m);
    }

    #endregion

    #region InStock Tests

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(100, true)]
    public void InStock_VariousStockLevels_ReturnsCorrectValue(int stock, bool expectedInStock)
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(stock: stock);

        // Act & Assert
        offer.InStock.Should().Be(expectedInStock);
    }

    [Fact]
    public void InStock_NegativeStock_ReturnsFalse()
    {
        // Arrange
        var offer = new BuyBoxOffer { Stock = -1 };

        // Act & Assert
        offer.InStock.Should().BeFalse();
    }

    #endregion

    #region ShippingPriority Tests

    [Fact]
    public void ShippingPriority_Express_Returns4()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            hasExpressShipping: true,
            hasStandardShipping: true,
            hasFbmShipping: true);

        // Act & Assert
        offer.ShippingPriority.Should().Be(4);
    }

    [Fact]
    public void ShippingPriority_FbmNoExpress_Returns3()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            hasExpressShipping: false,
            hasStandardShipping: true,
            hasFbmShipping: true);

        // Act & Assert
        offer.ShippingPriority.Should().Be(3);
    }

    [Fact]
    public void ShippingPriority_StandardOnly_Returns2()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            hasExpressShipping: false,
            hasStandardShipping: true,
            hasFbmShipping: false);

        // Act & Assert
        offer.ShippingPriority.Should().Be(2);
    }

    [Fact]
    public void ShippingPriority_NoShipping_Returns1()
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(
            hasExpressShipping: false,
            hasStandardShipping: false,
            hasFbmShipping: false);

        // Act & Assert
        offer.ShippingPriority.Should().Be(1);
    }

    [Theory]
    [InlineData(true, true, true, 4)]   // Express wins
    [InlineData(true, false, false, 4)] // Express only
    [InlineData(false, true, true, 3)]  // FBM without Express
    [InlineData(false, false, true, 3)] // FBM only
    [InlineData(false, true, false, 2)] // Standard only
    [InlineData(false, false, false, 1)] // None
    public void ShippingPriority_AllCombinations_ReturnsCorrectPriority(
        bool express, bool standard, bool fbm, int expectedPriority)
    {
        // Arrange
        var offer = new BuyBoxOffer
        {
            HasExpressShipping = express,
            HasStandardShipping = standard,
            HasFbmShipping = fbm
        };

        // Act & Assert
        offer.ShippingPriority.Should().Be(expectedPriority);
    }

    #endregion

    #region VendorRatePriority Tests

    [Theory]
    [InlineData("excellent", 4)]
    [InlineData("Excellent", 4)]
    [InlineData("EXCELLENT", 4)]
    [InlineData("very-good", 3)]
    [InlineData("Very-Good", 3)]
    [InlineData("good", 2)]
    [InlineData("Good", 2)]
    [InlineData("average", 1)]
    [InlineData("Average", 1)]
    [InlineData("poor", 0)]
    [InlineData("unknown", 0)]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    public void VendorRatePriority_VariousRatings_ReturnsCorrectPriority(
        string? vendorRate, int expectedPriority)
    {
        // Arrange
        var offer = BuyBoxTestFixtures.CreateCompetitorOffer(vendorRate: vendorRate);

        // Act & Assert
        offer.VendorRatePriority.Should().Be(expectedPriority);
    }

    #endregion

    #region Default Values Tests

    [Fact]
    public void NewOffer_HasCorrectDefaults()
    {
        // Arrange & Act
        var offer = new BuyBoxOffer();

        // Assert
        offer.VendorProductInfoId.Should().BeEmpty();
        offer.VendorId.Should().BeEmpty();
        offer.VendorName.Should().BeEmpty();
        offer.Price.Should().Be(0);
        offer.SpecialPrice.Should().BeNull();
        offer.DiscountPercent.Should().Be(0);
        offer.Stock.Should().Be(0);
        offer.IsVWare.Should().BeFalse();
        offer.InStock.Should().BeFalse();
    }

    #endregion

    #region Sorting Behavior Tests

    [Fact]
    public void Offers_SortByEffectivePrice_WorksCorrectly()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "c", price: 1_500_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "a", price: 1_000_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "b", price: 1_200_000m, specialPrice: 900_000m)
        };

        // Act
        var sorted = offers.OrderBy(o => o.EffectivePrice).ToList();

        // Assert
        sorted[0].VendorId.Should().Be("b"); // 900K (special price)
        sorted[1].VendorId.Should().Be("a"); // 1M
        sorted[2].VendorId.Should().Be("c"); // 1.5M
    }

    [Fact]
    public void Offers_SortByShippingPriority_WorksCorrectly()
    {
        // Arrange
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "standard",
                hasExpressShipping: false,
                hasStandardShipping: true,
                hasFbmShipping: false),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "express",
                hasExpressShipping: true,
                hasStandardShipping: true,
                hasFbmShipping: false),
            BuyBoxTestFixtures.CreateCompetitorOffer(
                vendorId: "fbm",
                hasExpressShipping: false,
                hasStandardShipping: true,
                hasFbmShipping: true)
        };

        // Act
        var sorted = offers.OrderByDescending(o => o.ShippingPriority).ToList();

        // Assert
        sorted[0].VendorId.Should().Be("express");
        sorted[1].VendorId.Should().Be("fbm");
        sorted[2].VendorId.Should().Be("standard");
    }

    #endregion
}
