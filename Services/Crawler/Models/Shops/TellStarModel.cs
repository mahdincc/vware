using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class TellStarModel : Dictionary<string, TellStar_Item>
    {
        [JsonProperty]
        public Dictionary<string, TellStar_Item> Items { get; set; }
    }

    public class TellStar_Item
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("price")]
        public long Price { get; set; }

        [JsonProperty("off_price")]
        public long OffPrice { get; set; }

        [JsonProperty("off_quantity")]
        public int OffQuantity { get; set; }

        [JsonProperty("in_off")]
        public bool InOff { get; set; }

        [JsonProperty("in_stock")]
        public bool InStock { get; set; }

        [JsonProperty("off_percent")]
        public int OffPercent { get; set; }

        [JsonProperty("quantity")]
        public int Quantity { get; set; }

        [JsonProperty("attribute_values")]
        public TellStar_AttributeValues AttributeValues { get; set; }
        //public Dictionary<string, int> AttributeValues { get; set; }
    }

    public class TellStar_AttributeValues
    {
        [JsonProperty("70")]
        public int WarrantyId { get; set; }

        [JsonProperty("71")]
        public int ColorId { get; set; }
    }
}
