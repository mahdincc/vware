using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Response model for Digikala category search API.
    /// Endpoint: https://api.digikala.com/v1/categories/{category}/search/?page={page}
    /// </summary>
    public class DigikalaSearchResponse
    {
        [JsonPropertyName("status")]
        public int Status { get; set; }

        [JsonPropertyName("data")]
        public DigikalaSearchData? Data { get; set; }
    }

    public class DigikalaSearchData
    {
        [JsonPropertyName("pager")]
        public DigikalaPager? Pager { get; set; }

        [JsonPropertyName("products")]
        public List<DigikalaSearchProduct>? Products { get; set; }

        // Filters have varying structures (price filter is different from attribute filters)
        // We don't need filters for our reference indexing, so use JsonElement to ignore structure
        [JsonPropertyName("filters")]
        public JsonElement? Filters { get; set; }
    }

    public class DigikalaPager
    {
        [JsonPropertyName("current_page")]
        public int CurrentPage { get; set; }

        [JsonPropertyName("total_pages")]
        public int TotalPages { get; set; }

        [JsonPropertyName("total_items")]
        public int TotalItems { get; set; }
    }

    public class DigikalaSearchProduct
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title_fa")]
        public string? TitleFa { get; set; }

        [JsonPropertyName("title_en")]
        public string? TitleEn { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("url")]
        public DigikalaProductUrl? Url { get; set; }

        [JsonPropertyName("data_layer")]
        public DigikalaDataLayer? DataLayer { get; set; }

        // default_variant can be an object, empty array [], or null depending on product status
        // Use JsonElement to handle all cases safely
        [JsonPropertyName("default_variant")]
        public JsonElement? DefaultVariant { get; set; }

        [JsonPropertyName("rating")]
        public DigikalaProductRating? Rating { get; set; }

        [JsonPropertyName("images")]
        public DigikalaProductImages? Images { get; set; }

        // Brand info from URL: https://www.digikala.com/brand/{brand-slug}/
        [JsonPropertyName("brand")]
        public DigikalaBrandInfo? Brand { get; set; }

        /// <summary>
        /// Extracts price from default_variant JsonElement.
        /// </summary>
        public long? GetSellingPrice()
        {
            if (DefaultVariant == null || DefaultVariant.Value.ValueKind != JsonValueKind.Object)
                return null;

            if (DefaultVariant.Value.TryGetProperty("price", out var priceElement) &&
                priceElement.ValueKind == JsonValueKind.Object &&
                priceElement.TryGetProperty("selling_price", out var sellingPrice))
            {
                return sellingPrice.GetInt64();
            }

            return null;
        }

        /// <summary>
        /// Gets variant status from default_variant JsonElement.
        /// </summary>
        public string? GetVariantStatus()
        {
            if (DefaultVariant == null || DefaultVariant.Value.ValueKind != JsonValueKind.Object)
                return null;

            if (DefaultVariant.Value.TryGetProperty("status", out var statusElement) &&
                statusElement.ValueKind == JsonValueKind.String)
            {
                return statusElement.GetString();
            }

            return null;
        }
    }

    public class DigikalaBrandInfo
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("title_fa")]
        public string? TitleFa { get; set; }

        [JsonPropertyName("title_en")]
        public string? TitleEn { get; set; }

        [JsonPropertyName("url")]
        public DigikalaProductUrl? Url { get; set; }
    }

    public class DigikalaProductUrl
    {
        [JsonPropertyName("uri")]
        public string? Uri { get; set; }
    }

    public class DigikalaDataLayer
    {
        [JsonPropertyName("brand")]
        public string? Brand { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("item_category2")]
        public string? ItemCategory2 { get; set; }

        [JsonPropertyName("item_category3")]
        public string? ItemCategory3 { get; set; }
    }

    // Note: DigikalaDefaultVariant removed - using JsonElement to handle varying structures
    // Price extraction handled via GetSellingPrice() method in DigikalaSearchProduct

    public class DigikalaProductRating
    {
        [JsonPropertyName("rate")]
        public double Rate { get; set; }

        [JsonPropertyName("count")]
        public int Count { get; set; }
    }

    public class DigikalaProductImages
    {
        [JsonPropertyName("main")]
        public DigikalaImageMain? Main { get; set; }
    }

    public class DigikalaImageMain
    {
        [JsonPropertyName("url")]
        public List<string>? Url { get; set; }
    }

}
