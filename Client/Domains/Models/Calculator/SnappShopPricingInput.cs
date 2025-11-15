using System;

namespace Domains.Models.Calculator
{
    /// <summary>
    /// ورودی موتور قیمت‌گذاری اسنپ‌شاپ
    /// </summary>
    public sealed record SnappShopPricingInput(
        long ProductNumber,
        string ShopCode,
        decimal PurchaseCost,
        decimal MinMarginPercent,
        decimal MaxMarginPercent,
        decimal CurrentMarketplacePrice,
        decimal CurrentBuyBoxPrice,
        int Stock,
        int WarehouseStock,
        decimal? MinPrice,
        decimal? MaxPrice
    );
}
