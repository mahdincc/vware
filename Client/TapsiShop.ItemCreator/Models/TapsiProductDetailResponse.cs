using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TapsiShop.ItemCreator.Models
{
    public class TapsiProductDetailResponse
    {
        [JsonPropertyName("data")]
        public TapsiProductDetailData? Data { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("messages")]
        public List<TapsiCreateItemMessage>? Messages { get; set; }
    }

    public class TapsiProductDetailData
    {
        [JsonPropertyName("uniqueProducts")]
        public List<TapsiUniqueProduct>? UniqueProducts { get; set; }
    }

    public class TapsiUniqueProduct
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("hsin")]
        public string? Hsin { get; set; }

        [JsonPropertyName("finalPrice")]
        public decimal? FinalPrice { get; set; }
    }
}
