using Newtonsoft.Json;

namespace Crawler.Models.Shops
{

    public class HamrahSeebModel
    {
        [JsonProperty("attributes")]
        public HamrahSeeb_Attributes Attributes { get; set; }

        [JsonProperty("display_price")]
        public long DisplayPrice { get; set; }

        [JsonProperty("display_regular_price")]
        public long DisplayRegularPrice { get; set; }

        [JsonProperty("is_in_stock")]
        public bool IsInStock { get; set; }

        [JsonProperty("sku")]
        public string Sku { get; set; }
    }

    public class HamrahSeeb_Attributes
    {
        [JsonProperty("attribute_pa_color")]
        public string? Color { get; set; }
    }

}
