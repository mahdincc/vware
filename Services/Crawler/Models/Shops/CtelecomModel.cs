namespace Crawler.Models.Shops
{
    public class CtelecomModel
    {
        public string ProductId { get; set; }
        public string ColorId { get; set; }
        public string AttributeColorId { get; set; }
        public string WarrantyId { get; set; }
        public string AttributeWarrantyId { get; set; }
    }

    public class CtelecomModel_Response
    {
        public string SKU { get; set; } = string.Empty;
        public string Price { get; set; } = string.Empty;
        public string? BasePricePangV { get; set; }
        public string DeliveryDate { get; set; } = string.Empty;
        public string StockAvailability { get; set; } = string.Empty;
        public bool IsInStockAvailability { get; set; }
        public string? Message { get; set; }
        public string OldPrice { get; set; } = string.Empty;
        public string FinalDiscountAmount { get; set; } = string.Empty;
    }
}
