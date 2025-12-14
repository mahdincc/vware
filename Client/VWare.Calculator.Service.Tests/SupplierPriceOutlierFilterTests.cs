using System.Linq;
using Domains.Enums;
using FluentAssertions;
using VWare.Calculator.Service.Helper;
using Xunit;

namespace VWare.Calculator.Service.Tests;

public class SupplierPriceOutlierFilterTests
{
    [Fact]
    public void Filter_Removes_ExtremeLowPrice_WhenBatchAndHistoryOutliers()
    {
        var offers = new[]
        {
            CreateOffer(Shop.GooshiShop, 100m),
            CreateOffer(Shop.Lipak, 102m),
            CreateOffer(Shop.TechnoLife, 98m),
            CreateOffer(Shop.Digikala, 20m)
        };

        var result = SupplierPriceOutlierFilter.Filter(offers, lastMarketPrice: 100m);

        result.FilteredOffers.Should().HaveCount(3);
        result.RemovedOffers.Should().ContainSingle(o => o.SupplierPrice == 20m && o.Shop == Shop.Digikala);
        result.UsedFallback.Should().BeFalse();
        result.BaselinePrice.Should().Be(99m);
    }

    [Fact]
    public void Filter_Keeps_All_When_PricesClustered()
    {
        var offers = new[]
        {
            CreateOffer(Shop.GooshiShop, 100m),
            CreateOffer(Shop.Lipak, 101m),
            CreateOffer(Shop.TechnoLife, 102m)
        };

        var result = SupplierPriceOutlierFilter.Filter(offers, lastMarketPrice: 100m);

        result.FilteredOffers.Should().HaveCount(3);
        result.RemovedOffers.Should().BeEmpty();
        result.UsedFallback.Should().BeFalse();
        result.BaselinePrice.Should().Be(101m);
    }

    [Fact]
    public void Filter_Keeps_Price_With_BatchDeviation_When_HistoryIsAligned()
    {
        var offers = new[]
        {
            CreateOffer(Shop.GooshiShop, 100m),
            CreateOffer(Shop.Lipak, 105m),
            CreateOffer(Shop.TechnoLife, 125m)
        };

        var result = SupplierPriceOutlierFilter.Filter(offers, lastMarketPrice: 130m);

        result.FilteredOffers.Should().HaveCount(3);
        result.RemovedOffers.Should().BeEmpty();
        result.UsedFallback.Should().BeFalse();
    }

    [Fact]
    public void Filter_FallsBack_When_All_Prices_Removed()
    {
        var offers = new[]
        {
            CreateOffer(Shop.GooshiShop, 5m),
            CreateOffer(Shop.Lipak, 7m)
        };

        var result = SupplierPriceOutlierFilter.Filter(offers, lastMarketPrice: 100m);

        result.UsedFallback.Should().BeTrue();
        result.FilteredOffers.Should().HaveCount(2);
        result.RemovedOffers.Should().HaveCount(2);
        result.FilteredOffers.Select(o => o.SupplierPrice).Should().BeEquivalentTo(new[] { 5m, 7m });
    }

    private static SupplierPriceItem CreateOffer(Shop shop, decimal price, string productCode = "P1")
    {
        return new SupplierPriceItem
        {
            Shop = shop,
            SupplierPrice = price,
            ProductCode = productCode,
            Seller = shop.ToString()
        };
    }
}
