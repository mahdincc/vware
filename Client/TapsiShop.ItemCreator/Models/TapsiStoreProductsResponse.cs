using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TapsiShop.ItemCreator.Models
{
    public sealed class TapsiStoreProductsResponse
    {
        [JsonPropertyName("data")]
        public TapsiStoreProductsData? Data { get; init; }
    }

    public sealed class TapsiStoreProductsData
    {
        [JsonPropertyName("products")]
        public TapsiStoreProductsPage? Products { get; init; }
    }

    public sealed class TapsiStoreProductsPage
    {
        [JsonPropertyName("pageNumber")]
        public int PageNumber { get; init; }

        [JsonPropertyName("pageSize")]
        public int PageSize { get; init; }

        [JsonPropertyName("totalItems")]
        public int TotalItems { get; init; }

        [JsonPropertyName("items")]
        public List<TapsiStoreProductItem> Items { get; init; } = new();
    }

    public sealed class TapsiStoreProductItem
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("parentId")]
        public string? ParentId { get; init; }

        [JsonPropertyName("hsin")]
        public string? Hsin { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("slug")]
        public string? Slug { get; init; }

        [JsonPropertyName("originalPrice")]
        public decimal? OriginalPrice { get; init; }

        [JsonPropertyName("finalPrice")]
        public decimal? FinalPrice { get; init; }

        [JsonPropertyName("discountPrice")]
        public decimal? DiscountPrice { get; init; }

        [JsonPropertyName("discount")]
        public decimal? Discount { get; init; }

        [JsonPropertyName("availability")]
        public bool? Availability { get; init; }

        [JsonPropertyName("inventory")]
        public int? Inventory { get; init; }

        [JsonPropertyName("category")]
        public TapsiStoreProductCategory? Category { get; init; }
    }

    public sealed class TapsiStoreProductCategory
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }
    }
}
