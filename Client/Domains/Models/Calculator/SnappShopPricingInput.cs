namespace Domains.Models.Calculator;

/// <summary>
/// ورودی محاسبات قیمت اسنپ‌شاپ (از ویوی calc.vw_SnappShopPricingInput).
/// این مدل هم در DbContext استفاده می‌شود، هم در SnappShopPricingEngine.
/// </summary>
public class SnappShopPricingInput
{
    // شماره‌ی محصول در SnappShop (کلید اصلی برای ما)
    public long ProductNumber { get; set; }

    // کد فروشگاه (q7eWZN و …)
    public string ShopCode { get; set; } = string.Empty;

    // قیمت خرید (هزینه‌ی واقعی ما)
    public decimal PurchaseCost { get; set; }

    // حاشیه سود حداقل و حداکثر (درصد)
    public decimal MinMarginPercent { get; set; }
    public decimal MaxMarginPercent { get; set; }

    // قیمت کف و سقف مجاز (اگر تنظیم شده باشند)
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }

    // قیمت فعلی در مارکت‌پلیس و قیمت BuyBox فعلی
    public decimal CurrentMarketplacePrice { get; set; }
    public decimal CurrentBuyBoxPrice { get; set; }

    // موجودی فعلی (برای تصمیمات بعدی اگر لازم شد)
    public int Stock { get; set; }
    public int WarehouseStock { get; set; }
}
