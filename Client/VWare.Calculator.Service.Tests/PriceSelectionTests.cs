using Domains;
using ShopEnum = Domains.Enums.Shop;
using FluentAssertions;
using VWare.Calculator.Service.Infrastructure;
using Xunit;

namespace VWare.Calculator.Service.Tests;

public class PriceSelectionTests
{
    [Fact]
    public void SelectSupplierPrice_UsesProductsPriceForGooshiOnlineAndDiscountForOthers()
    {
        var product = new Product
        {
            Link = "https://example.com/product",
            Name = "Test Product",
            Seller = "Vendor",
            Color = "Black",
            Price = 1_000_000,
            PriceWithDiscount = 900_000,
            PriceDiscountPercent = 10
        };

        Price.SelectSupplierPrice(product, ShopEnum.GooshiOnline).Should().Be(1_000_000);
        Price.SelectSupplierPrice(product, ShopEnum.Digikala).Should().Be(900_000);
    }
}
