using System.ComponentModel;

namespace Domains.ViewModels
{
    public class ProductShopViewModel
    {
        public string Link { get; set; }
        public string Name { get; set; }

        public string? EnName { get; set; }

        public string Category { get; set; }

        public string Brand { get; set; }

        public string? Warranty { get; set; }

        public string? Guarantee { get; set; }

        public string? PartNumber { get; set; }

        public string? Status { get; set; }

        public string Seller { get; set; }

        public string SellerLink { get; set; }

        public string DeliveryType { get; set; }

        public string Color { get; set; }

        public Int64 Price { get; set; }

        public Int64 PriceWithDiscount { get; set; }

        public int PriceDiscountPercent { get; set; }

        public string? PriceUnit { get; set; }

        [DefaultValue(false)]
        public bool IsInBox { get; set; }

    }

    public class ProductWarrantyViewModel
    {
        public required string Warranty { get; set; }
        public ProductPriceViewModel? Price { get; set; }
    }

    public class ProductPriceViewModel
    {
        public Int64 Price { get; set; }
        public Int64 PriceWithDiscount { get; set; }
        public int PriceDiscountPercent { get; set; }
        public string? PriceUnit { get; set; }
    }
}
