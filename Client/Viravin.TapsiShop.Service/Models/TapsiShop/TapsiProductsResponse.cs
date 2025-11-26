using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viravin.TapsiShop.Service.Models.TapsiShop
{
    public class TapsiProductsResponse
    {
        [JsonPropertyName("data")]
        public TapsiProductsData? Data { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("messages")]
        public List<string>? Messages { get; set; }
    }

    public class TapsiProductsData
    {
        [JsonPropertyName("page")]
        public int Page { get; set; }

        [JsonPropertyName("pageSize")]
        public int PageSize { get; set; }

        [JsonPropertyName("totalCount")]
        public int TotalCount { get; set; }

        [JsonPropertyName("items")]
        public List<TapsiProductItem> Items { get; set; } = new();
    }

    public class TapsiProductItem
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("productName")]
        public string? ProductName { get; set; }

        [JsonPropertyName("hsin")]
        public string? Hsin { get; set; }

        [JsonPropertyName("sku")]
        public string? Sku { get; set; }

        [JsonPropertyName("originalPrice")]
        public decimal? OriginalPrice { get; set; }

        [JsonPropertyName("finalPrice")]
        public decimal? FinalPrice { get; set; }

        [JsonPropertyName("minimalPerOrder")]
        public int? MinimalPerOrder { get; set; }

        [JsonPropertyName("maximalPerOrder")]
        public int? MaximalPerOrder { get; set; }

        [JsonPropertyName("onHandQuantity")]
        public int? OnHandQuantity { get; set; }
    }
}
