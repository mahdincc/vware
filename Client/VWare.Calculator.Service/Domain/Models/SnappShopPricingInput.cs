namespace Domains.Models.Calculator;

/// <summary>
/// Typed input for SnappShop pricing calculations.
/// Used by SnappShopPricingEngine.Calculate().
/// </summary>
public class SnappShopPricingInput
{
    public long ProductNumber { get; set; }
    public string ShopCode { get; set; } = string.Empty;
    public decimal PurchaseCost { get; set; }
    public decimal MinMarginPercent { get; set; }
    public decimal MaxMarginPercent { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal CurrentMarketplacePrice { get; set; }
    public decimal CurrentBuyBoxPrice { get; set; }
    public int Stock { get; set; }
    public int WarehouseStock { get; set; }
}
