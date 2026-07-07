using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class TechnoLifeModel
    {
        [JsonProperty("props")]
        public TechnoLife_Props Props { get; set; }
    }

    public class TechnoLife_Props
    {
        [JsonProperty("pageProps")]
        public TechnoLife_PageProps PageProps { get; set; }
    }

    public class TechnoLife_PageProps
    {
        [JsonProperty("dehydratedState")]
        public TechnoLife_DehydratedState DehydratedState { get; set; }
    }

    public class TechnoLife_DehydratedState
    {
        [JsonProperty("mutations")]
        public List<object> Mutations { get; set; }

        [JsonProperty("queries")]
        public List<TechnoLife_Query> Queries { get; set; }
    }

    public class TechnoLife_Query
    {
        [JsonProperty("state")]
        public TechnoLife_State State { get; set; }
    }

    public class TechnoLife_State
    {
        [JsonProperty("data")]
        //public TechnoLife_Data Data { get; set; }
        public Object? Data { get; set; }
    }

    public class TechnoLife_Data
    {
        [JsonProperty("product_info")]
        public TechnoLife_ProductInfo ProductInfo { get; set; }

        [JsonProperty("seller_items_component")]
        public List<TechnoLife_SellerItemsComponent> SellerItemsComponent { get; set; }
    }

    public class TechnoLife_ProductInfo
    {
        [JsonProperty("_id")]
        public string Id { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("canonical")]
        public string Canonical { get; set; }

        [JsonProperty("model")]
        public string Model { get; set; }

        [JsonProperty("score_count")]
        public int? ScoreCount { get; set; }

        [JsonProperty("is_available")]
        public bool IsAvailable { get; set; }

        [JsonProperty("show_color")]
        public bool ShowColor { get; set; }

        [JsonProperty("category")]
        public TechnoLife_Category Category { get; set; }

        [JsonProperty("brand")]
        public TechnoLife_Brand Brand { get; set; }

        [JsonProperty("score_avg")]
        public double ScoreAvg { get; set; }

        [JsonProperty("color_items")]
        public List<TechnoLife_ColorItem>? ColorItems { get; set; }
    }

    public class TechnoLife_Category
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("id")]
        public string Id { get; set; }
    }

    public class TechnoLife_Brand
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("enName")]
        public string EnName { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }
    }

    public class TechnoLife_ColorItem
    {
        [JsonProperty("_id")]
        public string Id { get; set; }

        [JsonProperty("color")]
        public TechnoLife_Color Color { get; set; }

        [JsonProperty("image")]
        public TechnoLife_Image Image { get; set; }

        [JsonProperty("seller")]
        public string Seller { get; set; }

        [JsonProperty("price")]
        public long Price { get; set; }

        [JsonProperty("guarantee")]
        public string Guarantee { get; set; }

        [JsonProperty("discount")]
        public string Discount { get; set; }

        [JsonProperty("deadline")]
        public string Deadline { get; set; }

        [JsonProperty("start_date")]
        public string StartDate { get; set; }

        [JsonProperty("is_permanent")]
        public bool IsPermanent { get; set; }

        [JsonProperty("discount_time")]
        public string DiscountTime { get; set; }

        [JsonProperty("daily_repeat")]
        public int DailyRepeat { get; set; }

        [JsonProperty("delivery_text")]
        public string DeliveryText { get; set; }

        [JsonProperty("stock_text")]
        public string StockText { get; set; }

        [JsonProperty("discounted_price")]
        public long DiscountedPrice { get; set; }

        [JsonProperty("free_delivery")]
        public string FreeDelivery { get; set; }

        [JsonProperty("marketing_group")]
        public string MarketingGroup { get; set; }

        [JsonProperty("available")]
        public int Available { get; set; }

        [JsonProperty("leave_time")]
        public int LeaveTime { get; set; }

        [JsonProperty("in_stock")]
        public int InStock { get; set; }
    }

    public class TechnoLife_Color
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("value")]
        public string Value { get; set; }

        [JsonProperty("unit")]
        public string Unit { get; set; }

        [JsonProperty("unit_code")]
        public string UnitCode { get; set; }
    }

    public class TechnoLife_Image
    {
        [JsonProperty("image")]
        public string ImageUrl { get; set; }

        [JsonProperty("alt_image")]
        public string AltImage { get; set; }
    }

    public class TechnoLife_SellerItemsComponent
    {
        [JsonProperty("color")]
        public TechnoLife_Color Color { get; set; }

        [JsonProperty("seller_items")]
        public List<TechnoLife_SellerItem> SellerItems { get; set; }
    }

    public class TechnoLife_SellerItem
    {
        [JsonProperty("_id")]
        public string Id { get; set; }

        [JsonProperty("seller")]
        public string Seller { get; set; }

        [JsonProperty("price")]
        public long? Price { get; set; }

        [JsonProperty("guarantee")]
        public string Guarantee { get; set; }

        [JsonProperty("discount")]
        public string Discount { get; set; }

        [JsonProperty("discounted_price")]
        public long? DiscountedPrice { get; set; }

        [JsonProperty("marketing_group")]
        public string MarketingGroup { get; set; }

        [JsonProperty("deadline")]
        public string Deadline { get; set; }

        [JsonProperty("stock_text")]
        public string StockText { get; set; }

        [JsonProperty("delivery_text")]
        public string DeliveryText { get; set; }

        [JsonProperty("available")]
        public int? Available { get; set; }

        [JsonProperty("in_stock")]
        public int? InStock { get; set; }

    }

}