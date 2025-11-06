using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class DigikalaModel
    {
        [JsonProperty("status")]
        public int Status { get; set; }

        [JsonProperty("data")]
        public Digikala_Data Data { get; set; }
    }

    public class Digikala_Data
    {
        [JsonProperty("product")]
        public Digikala_Product Product { get; set; }
    }

    public class Digikala_Product
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("title_fa")]
        public string TitleFa { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("product_type")]
        public string ProductType { get; set; }

        [JsonProperty("colors")]
        public List<Digikala_Color> Colors { get; set; }

        //[JsonProperty("default_variant")]
        ////public Digikala_Variant? DefaultVariant { get; set; }
        //public object DefaultVariant { get; set; }

        [JsonProperty("category")]
        public Digikala_Category Category { get; set; }

        [JsonProperty("brand")]
        public Digikala_Brand Brand { get; set; }

        [JsonProperty("variants")]
        public object Variants { get; set; }
        //public List<Digikala_Variant>? Variants { get; set; }
    }

    public class Digikala_Color
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("hex_code")]
        public string HexCode { get; set; }
    }

    public class Digikala_Variant
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("lead_time")]
        public int LeadTime { get; set; }

        [JsonProperty("rank")]
        public double Rank { get; set; }

        [JsonProperty("rate")]
        public double Rate { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("properties")]
        public Digikala_Properties Properties { get; set; }

        [JsonProperty("warranty")]
        public Digikala_Warranty Warranty { get; set; }

        [JsonProperty("color")]
        public Digikala_Color Color { get; set; }

        [JsonProperty("seller")]
        public Digikala_Seller Seller { get; set; }

        [JsonProperty("price")]
        public Digikala_Price Price { get; set; }

        [JsonProperty("shipment_methods")]
        public Digikala_ShipmentMethods ShipmentMethods { get; set; }
    }

    public class Digikala_Properties
    {
        [JsonProperty("is_fast_shipping")]
        public bool IsFastShipping { get; set; }

        [JsonProperty("is_ship_by_seller")]
        public bool IsShipBySeller { get; set; }

        [JsonProperty("is_multi_warehouse")]
        public bool IsMultiWarehouse { get; set; }

        [JsonProperty("has_similar_variants")]
        public bool HasSimilarVariants { get; set; }

        [JsonProperty("is_rural")]
        public bool IsRural { get; set; }

        [JsonProperty("in_digikala_warehouse")]
        public bool InDigikalaWarehouse { get; set; }
    }

    public class Digikala_Warranty
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("title_fa")]
        public string TitleFa { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }
    }

    public class Digikala_Seller
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("url")]
        public string Url { get; set; }

        [JsonProperty("rating")]
        public Digikala_Rating Rating { get; set; }

        [JsonProperty("properties")]
        public Digikala_Properties SellerProperties { get; set; }

        //[JsonProperty("stars")]
        //public double Stars { get; set; }

        [JsonProperty("grade")]
        public Digikala_Grade Grade { get; set; }

        [JsonProperty("registration_date")]
        public string RegistrationDate { get; set; }
    }

    public class Digikala_Rating
    {
        [JsonProperty("total_rate")]
        public double TotalRate { get; set; }

        [JsonProperty("total_count")]
        public int TotalCount { get; set; }

        //[JsonProperty("commitment")]
        //public double Commitment { get; set; }

        //[JsonProperty("no_return")]
        //public double NoReturn { get; set; }

        //[JsonProperty("on_time_shipping")]
        //public double OnTimeShipping { get; set; }
    }

    public class Digikala_Grade
    {
        [JsonProperty("label")]
        public string Label { get; set; }

        [JsonProperty("color")]
        public string Color { get; set; }
    }

    public class Digikala_Price
    {
        [JsonProperty("selling_price")]
        public long SellingPrice { get; set; }

        [JsonProperty("rrp_price")]
        public long RrpPrice { get; set; }

        [JsonProperty("order_limit")]
        public int OrderLimit { get; set; }

        [JsonProperty("discount_percent")]
        public int DiscountPercent { get; set; }
    }

    public class Digikala_ShipmentMethods
    {
        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("has_lead_time")]
        public bool HasLeadTime { get; set; }

        [JsonProperty("providers")] 
        public List<Digikala_Provider> Providers { get; set; }
    }

    public class Digikala_Provider
    {
        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("has_lead_time")]
        public bool HasLeadTime { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }
    }

    public class Digikala_Category
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("title_fa")]
        public string TitleFa { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }
    }

    public class Digikala_Brand
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("title_fa")]
        public string TitleFa { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }
    }

}
