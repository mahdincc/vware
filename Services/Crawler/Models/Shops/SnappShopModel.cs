using Newtonsoft.Json;

namespace Crawler.Models.Shops
{
    public class SnappShopModel
    {
        [JsonProperty("status")]
        public bool Status { get; set; }

        [JsonProperty("data")]
        public SnappShop_Data Data { get; set; }
    }

    public class SnappShop_Data
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("configurable_attribute")]
        public List<SnappShop_ConfigurableAttribute> ConfigurableAttribute { get; set; }

        [JsonProperty("variants")]
        public List<SnappShop_Variant> Variants { get; set; }

        [JsonProperty("default_variant")]
        public SnappShop_DefaultVariant DefaultVariant { get; set; }

        [JsonProperty("vendors")]
        public List<SnappShop_VendorInfo> Vendors { get; set; }

        [JsonProperty("categories")]
        public List<SnappShop_Category> Categories { get; set; }

        [JsonProperty("content")]
        public SnappShop_Content Content { get; set; }

        [JsonProperty("brand")]
        public SnappShop_Brand Brand { get; set; }

        [JsonProperty("warranties")]
        public List<SnappShop_Warranty> Warranties { get; set; }

        [JsonProperty("page")]
        public SnappShop_Page Page { get; set; }
    }

    public class SnappShop_ConfigurableAttribute
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("value")]
        public SnappShop_AttributeValue Value { get; set; }
    }

    public class SnappShop_AttributeValue
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("hex_code")]
        public string HexCode { get; set; }
    }

    public class SnappShop_Variant
    {
        [JsonProperty("variation_id")]
        public string VariationId { get; set; }

        [JsonProperty("attribute_ids")]
        public List<SnappShop_AttributeId> AttributeIds { get; set; }

        [JsonProperty("vendor")]
        public List<SnappShop_Vendor> Vendor { get; set; }

        [JsonProperty("active_vendors")]
        public int ActiveVendors { get; set; }

        [JsonProperty("min_price_vendor")]
        public object MinPriceVendor { get; set; }
    }

    public class SnappShop_AttributeId
    {
        [JsonProperty("attribute_id")]
        public string AttributeId { get; set; }

        [JsonProperty("attribute_value_id")]
        public string AttributeValueId { get; set; }
    }

    public class SnappShop_Vendor
    {
        [JsonProperty("vendor_product_info_id")]
        public string VendorProductInfoId { get; set; }

        [JsonProperty("vendor_id")]
        public string VendorId { get; set; }

        [JsonProperty("price")]
        public long Price { get; set; }

        [JsonProperty("special_price")]
        public long SpecialPrice { get; set; }

        [JsonProperty("special_price_percent_discount")]
        public int SpecialPricePercentDiscount { get; set; }

        [JsonProperty("price_changed_at")]
        public string PriceChangedAt { get; set; }

        [JsonProperty("special-price_changed_at")]
        public string SpecialPriceChangedAt { get; set; }

        [JsonProperty("stock")]
        public int Stock { get; set; }

        [JsonProperty("vendor_rate")]
        public string VendorRate { get; set; }

        [JsonProperty("is_available_in_shop")]
        public bool IsAvailableInShop { get; set; }

        [JsonProperty("is_available_in_vendor_inventory")]
        public bool IsAvailableInVendorInventory { get; set; }

        [JsonProperty("show_remaining_stock")]
        public bool ShowRemainingStock { get; set; }

        [JsonProperty("warranty_id")]
        public string WarrantyId { get; set; }

        [JsonProperty("shipment")]
        public SnappShop_Shipment Shipment { get; set; }

        [JsonProperty("snapp_pay_installment")]
        public List<object> SnappPayInstallment { get; set; }

        [JsonProperty("special_price_discount_type")]
        public string SpecialPriceDiscountType { get; set; }
    }

    public class SnappShop_Shipment
    {
        [JsonProperty("normal")]
        public SnappShop_ShippingOption Normal { get; set; }

        [JsonProperty("asap")]
        public SnappShop_ShippingOption Asap { get; set; }

        [JsonProperty("ship_by_seller")]
        public SnappShop_ShippingOption ShipBySeller { get; set; }

        [JsonProperty("heavy")]
        public SnappShop_ShippingOption Heavy { get; set; }

        [JsonProperty("heavy_ship_by_seller")]
        public SnappShop_ShippingOption HeavyShipBySeller { get; set; }
    }

    public class SnappShop_ShippingOption
    {
        [JsonProperty("enabled")]
        public bool Enabled { get; set; }
    }

    public class SnappShop_DefaultVariant
    {
        [JsonProperty("variation_id")]
        public string VariationId { get; set; }

        [JsonProperty("vendor_product_info_id")]
        public string VendorProductInfoId { get; set; }

        [JsonProperty("vendor_id")]
        public string VendorId { get; set; }

        [JsonProperty("attribute")]
        public List<SnappShop_AttributeId> Attribute { get; set; }

        [JsonProperty("min_price_vendor")]
        public object MinPriceVendor { get; set; }
    }

    public class SnappShop_VendorInfo
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }

        [JsonProperty("href")]
        public string Href { get; set; }
    }

    public class SnappShop_Category
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("href")]
        public string Href { get; set; }
    }

    public class SnappShop_Content
    {
        [JsonProperty("title_fa")]
        public string TitleFa { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }
    }

    public class SnappShop_Brand
    {
        [JsonProperty("title_fa")]
        public string TitleFa { get; set; }

        [JsonProperty("title_en")]
        public string TitleEn { get; set; }
    }

    public class SnappShop_Warranty
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("company_title")]
        public string CompanyTitle { get; set; }

        [JsonProperty("duration")]
        public string Duration { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }
    }

    public class SnappShop_Page
    {
        [JsonProperty("is_deactive")]
        public bool IsDeactive { get; set; }

        [JsonProperty("redirect_url")]
        public string RedirectUrl { get; set; }

        [JsonProperty("status_code")]
        public int StatusCode { get; set; }

        [JsonProperty("extra_meta")]
        public List<SnappShop_ExtraMeta> ExtraMeta { get; set; }
    }

    public class SnappShop_ExtraMeta
    {
        [JsonProperty("property")]
        public string Property { get; set; }

        [JsonProperty("content")]
        public string Content { get; set; }
    }
}
