using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class PershiaMobile_Product
    {
        [JsonProperty("id_product")]
        public int IdProduct { get; set; }

        [JsonProperty("link_rewrite")]
        public string LinkRewrite { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("qty")]
        public int Qty { get; set; }

        [JsonProperty("default_quantity")]
        public int DefaultQuantity { get; set; }

        [JsonProperty("out_of_stock")]
        public int OutOfStock { get; set; }

        [JsonProperty("available_quantity")]
        public int AvailableQuantity { get; set; }

        [JsonProperty("description_short")]
        public string DescriptionShort { get; set; }

        [JsonProperty("default_id_product_attribute")]
        public int DefaultIdProductAttribute { get; set; }

        [JsonProperty("combinations")]
        public Dictionary<string, PershiaMobile_Combinations> Combinations { get; set; }

        public bool IsOutOfStock()
        {
            return 
                Combinations != null && 
                Combinations.Values.All(c => c.Price == 0);
        }
    }

    public class PershiaMobile_Combinations
    {
        [JsonProperty("price")]
        public long Price { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("specific_prices")]
        public List<object>? SpecificPrices { get; set; }

        [JsonProperty("out_of_stock")]
        public int OutOfStock { get; set; }
    }

}
