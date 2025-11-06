using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class FarnaaModel
    {
        [JsonProperty("VariantId")]
        public int VariantId { get; set; }

        [JsonProperty("MainPrice")]
        public long Price { get; set; }

        [JsonProperty("SellerPrice")]
        public long PriceWithDiscount { get; set; }

        [JsonProperty("Guarantee")]
        public string Warranty { get; set; }

        [JsonProperty("ProductOption")]
        public string Color { get; set; }
    }

    public class FarnaaModel_Product
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("brand")]
        public FarnaaModel_Brand Brand { get; set; }
    }

    public class FarnaaModel_Brand
    {
        [JsonProperty("@type")]
        public string Type { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }
}
