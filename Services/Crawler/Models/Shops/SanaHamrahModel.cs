using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class SanaHamrahModel
    {
        [JsonProperty("productId")]
        public int ProductId { get; set; }

        [JsonProperty("sku")]
        public string Sku { get; set; }

        [JsonProperty("price")]
        public string Price { get; set; }

        [JsonProperty("stockAvailability")]
        public string? StockAvailability { get; set; }

        [JsonProperty("isFreeShipping")]
        public bool IsFreeShipping { get; set; }

        [JsonProperty("message")]
        public string? Message { get; set; }
    }
}
