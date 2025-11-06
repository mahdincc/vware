using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class GooshiShopModel
    {
        [JsonProperty("FirstAttributeId")]
        public int ColorId { get; set; }

        [JsonProperty("FirstAttributeValue")]
        public int ColorValue { get; set; }

        [JsonProperty("SecondAttributeId")]
        public int WarrantyId { get; set; }

        [JsonProperty("SecondAttributeValue")]
        public int WarrantyValue { get; set; }
    }

    public class GooshiShopModel_Response
    {
        [JsonProperty("productId")]
        public int ProductId { get; set; }

        [JsonProperty("sku")]
        public string SKU { get; set; }

        [JsonProperty("price")]
        public string Price { get; set; }

        [JsonProperty("priceValue")]
        public decimal PriceValue { get; set; }

        [JsonProperty("priceWithoutDiscount")]
        public string PriceWithoutDiscount { get; set; }

        [JsonProperty("priceWithoutDiscountValue")]
        public decimal PriceWithoutDiscountValue { get; set; }

        [JsonProperty("discountPercentage")]
        public string DiscountPercentage { get; set; }

        [JsonProperty("stockAvailabilityType")]
        public string StockAvailabilityType { get; set; }
    }

    public class GooshiShopColorWarrantyPriceModel
    {
        public string Color { get; set; }
        public string Warranty { get; set; }
        public string PriceUnit { get; set; }
        public long Price { get; set; }
        public int DiscountPercent { get; set; }
        public long PriceWithDiscount { get; set; }
    }

    public class GooshiShopModel_Product
    {
        [JsonProperty("@type")]
        public string Type { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("alternateName")]
        public string AlternateName { get; set; }

        [JsonProperty("sku")]
        public string Sku { get; set; }

        [JsonProperty("mpn")]
        public string Mpn { get; set; }

        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("brand")]
        public GooshiShopModel_Brand Brand { get; set; }
    }

    public class GooshiShopModel_Brand
    {
        [JsonProperty("@type")]
        public string Type { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

}
