using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class HamrahTelModel
    {
        [JsonProperty("data")]
        public HamrahTel_Data Data { get; set; }
    }

    public class HamrahTel_Data
    {
        [JsonProperty("publicProduct")]
        public HamrahTel_PublicProduct? PublicProduct { get; set; }
    }

    public class HamrahTel_PublicProduct
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("isAvailable")]
        public bool IsAvailable { get; set; }

        [JsonProperty("slug")]
        public string Slug { get; set; }

        [JsonProperty("variants")]
        public List<HamrahTel_Variant> Variants { get; set; }

        [JsonProperty("category")]
        public HamrahTel_Category Category { get; set; }

        [JsonProperty("attributes")]
        public List<HamrahTel_Attributes> Attributes { get; set; }
    }

    public class HamrahTel_Attributes
    {
        [JsonProperty("attribute")]
        public HamrahTel_Attributes_Attribute Attribute { get; set; }

        [JsonProperty("values")]
        public List<HamrahTel_Attributes_Values>? Values { get; set; }
    }

    public class HamrahTel_Attributes_Values
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("value")]
        public string? Value { get; set; }
    }

    public class HamrahTel_Attributes_Attribute
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("slug")]
        public string Slug { get; set; }
    }

    public class HamrahTel_Variant
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Color { get; set; }

        [JsonProperty("quantityAvailable")]
        public int QuantityAvailable { get; set; }

        [JsonProperty("pricing")]
        public HamrahTel_Pricing? Pricing { get; set; }
    }

    public class HamrahTel_Pricing
    {
        [JsonProperty("price")]
        public HamrahTel_Price Price { get; set; }

        [JsonProperty("priceUndiscounted")]
        public HamrahTel_Price PriceUndiscounted { get; set; }
    }

    public class HamrahTel_Price
    {
        [JsonProperty("gross")]
        public HamrahTel_Gross Gross { get; set; }
    }

    public class HamrahTel_Gross
    {
        [JsonProperty("amount")]
        public long Amount { get; set; }
    }

    public class HamrahTel_Category
    {
        [JsonProperty("name")]
        public string Name { get; set; }
    }

}
