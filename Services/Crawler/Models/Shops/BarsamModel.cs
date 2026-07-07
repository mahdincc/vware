using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class BarsamModel
    {
        [JsonProperty("attributes")]
        public BarsamModel_ProductAttributes Attributes { get; set; }

        [JsonProperty("availability_html")]
        public string AvailabilityHtml { get; set; }

        [JsonProperty("display_price")]
        public long DisplayPrice { get; set; }

        [JsonProperty("display_regular_price")]
        public long DisplayRegularPrice { get; set; }

        [JsonProperty("is_in_stock")]
        public bool IsInStock { get; set; }

        [JsonProperty("is_purchasable")]
        public bool IsPurchasable { get; set; }
    }

    public class BarsamModel_ProductAttributes
    {
        [JsonProperty("attribute_pa_guaranty")]
        public string AttributePaGuaranty { get; set; }

        [JsonProperty("attribute_pa_color")]
        public string AttributePaColor { get; set; }
    }
}
