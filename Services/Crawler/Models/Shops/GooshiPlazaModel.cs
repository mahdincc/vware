using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class GooshiPlazaModel
    {
        [JsonProperty("attributes")]
        public GooshiPlaza_Attributes Attributes { get; set; }

        [JsonProperty("display_price")]
        public long DisplayPrice { get; set; }

        [JsonProperty("display_regular_price")]
        public long DisplayRegularPrice { get; set; }

        [JsonProperty("is_in_stock")]
        public bool IsInStock { get; set; }
    }

    public class GooshiPlaza_Attributes
    {
        [JsonProperty("attribute_pa_color")]
        public string Color { get; set; }

        [JsonProperty("attribute_pa_guarantee")]
        public string Guarantee { get; set; }

        [JsonProperty("attribute_pa_manufacturer")]
        public string? Manufacturer { get; set; }
    }
}
