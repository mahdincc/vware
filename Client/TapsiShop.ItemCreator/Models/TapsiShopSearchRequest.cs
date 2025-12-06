using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TapsiShop.ItemCreator.Models
{
    public sealed class TapsiShopSearchRequest
    {
        [JsonPropertyName("term")]
        public string? Term { get; init; } = string.Empty;

        [JsonPropertyName("categoryIds")]
        public List<string> CategoryIds { get; init; } = new();

        [JsonPropertyName("brandIds")]
        public List<string> BrandIds { get; init; } = new();

        [JsonPropertyName("finalExpressDeterminations")]
        public List<string> FinalExpressDeterminations { get; init; } = new();

        [JsonPropertyName("collectionId")]
        public string? CollectionId { get; init; }

        [JsonPropertyName("storeId")]
        public string? StoreId { get; init; }

        [JsonPropertyName("attributeFilters")]
        public List<object> AttributeFilters { get; init; } = new();

        [JsonPropertyName("canDeliverInPerson")]
        public bool CanDeliverInPerson { get; init; }

        [JsonPropertyName("isPurchaseCouponOnly")]
        public bool IsPurchaseCouponOnly { get; init; }

        [JsonPropertyName("pageSize")]
        public int PageSize { get; init; } = 54;

        [JsonPropertyName("pageNumber")]
        public int PageNumber { get; init; } = 1;

        [JsonPropertyName("searchOption")]
        public int SearchOption { get; init; } = 3;

        [JsonIgnore]
        public string? OriginalSearchUrl { get; set; }
    }
}
