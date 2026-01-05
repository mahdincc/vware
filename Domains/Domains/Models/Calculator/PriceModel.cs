using System.ComponentModel;

namespace Domains.Models.Calculator
{
    public class PriceModel
    {
        public Domains.Enums.Shop shop { get; set; }

        public Int64 ProductPrice { get; set; }

        public decimal BuyPrice { get; set; }

        public decimal? PriceWithDiscount { get; set; }
        
        public string ProductName { get; set; }
        
        public string ProductSeller { get; set; }
        
        public bool IsViravin { get; set; }
        
        public string ProductColor { get; set; }
        
        public string ProductWarranty { get; set; }
        
        public string ProductDeliveryType { get; set; }
        
        [DefaultValue(false)]
        public bool IsNoCompetitor { get; set; }

        public string ProductLink { get; set; }

        public bool IsInBox { get; set; }

        public bool CanGetBox { get; set; }

        public System.Guid? ProductId { get; set; } = null;

        /// <summary>
        /// UTC timestamp when the supplier price was last crawled (from SupplierOfferPrices.LastCrawledAtUtc).
        /// </summary>
        public System.DateTime? LastCrawledAtUtc { get; set; }
    }

    public class ExtraPriceModel
    {
        public long? ChargerPrice { get; set; } = null;
    }
}
