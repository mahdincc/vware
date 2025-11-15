using System;

namespace Domains.Models.Calculator
{
    public class SnappShopPricingInput
    {
        public long ProductNumber { get; set; }
        public string TitleEn { get; set; } = default!;

        public decimal CurrentMarketplacePrice { get; set; }
        public decimal CurrentBuyBoxPrice { get; set; }

        public int Stock { get; set; }
        public int WarehouseStock { get; set; }

        public string ShopCode { get; set; } = default!;

        public decimal PurchaseCost { get; set; }
        public decimal MinMarginPercent { get; set; }
        public decimal MaxMarginPercent { get; set; }

        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
    }
}
