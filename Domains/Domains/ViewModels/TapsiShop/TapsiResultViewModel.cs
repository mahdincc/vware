using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Domains.ViewModels.TapsiShop
{
    public class TapsiResultViewModel
    {
        [JsonPropertyName("data")]
        public DataResult? Data { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("messages")]
        public List<string>? Messages { get; set; }
    }

    public class DataResult
    {
        [JsonPropertyName("status")]
        public bool Status { get; set; }

        [JsonPropertyName("data")]
        public List<ItemResult>? Data { get; set; }
    }

    public class ItemResult
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("sku")]
        public string? Sku { get; set; }

        [JsonPropertyName("status")]
        public bool Status { get; set; }

        [JsonPropertyName("messages")]
        public List<object>? Messages { get; set; }

        [JsonPropertyName("currentOriginalPrice")]
        public decimal? CurrentOriginalPrice { get; set; }

        [JsonPropertyName("currentFinalPrice")]
        public decimal? CurrentFinalPrice { get; set; }

        [JsonPropertyName("currentOnHandQuantity")]
        public int? CurrentOnHandQuantity { get; set; }

        [JsonPropertyName("referenceCode")]
        public string? ReferenceCode { get; set; }
    }
}
