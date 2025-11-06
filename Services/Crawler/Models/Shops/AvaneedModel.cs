using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class AvaneedModel
    {
        [JsonProperty("attributes")]
        public AvaneedModel_ProductAttributes Attributes { get; set; }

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

    public class AvaneedModel_ProductAttributes
    {
        [JsonProperty("attribute_pa_guarantee")]
        public string AttributePaGuaranty { get; set; }

        [JsonProperty("attribute_pa_body-color")]
        public string AttributePaColor { get; set; }
    }
}
