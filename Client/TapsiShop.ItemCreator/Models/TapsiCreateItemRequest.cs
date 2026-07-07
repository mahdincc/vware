using System.Text.Json.Serialization;

namespace TapsiShop.ItemCreator.Models
{
    public class TapsiCreateItemRequest
    {
        [JsonPropertyName("items")]
        public List<TapsiCreateItemRequestItem> Items { get; set; } = new();
    }

    public class TapsiCreateItemRequestItem
    {
        [JsonPropertyName("sourceSimpleProductId")]
        public string SourceSimpleProductId { get; set; } = default!;

        [JsonPropertyName("originalPrice")]
        public long OriginalPrice { get; set; }

        [JsonPropertyName("finalPrice")]
        public long FinalPrice { get; set; }

        [JsonPropertyName("onHandQty")]
        public int OnHandQty { get; set; }

        [JsonPropertyName("preparationTimeOnHourlyBasis")]
        public int PreparationTimeOnHourlyBasis { get; set; }

        [JsonPropertyName("newMultiplicationEffectiveAttributesValues")]
        public Dictionary<string, string> NewMultiplicationEffectiveAttributesValues { get; set; } = new();

        [JsonPropertyName("clientProductId")]
        public string ClientProductId { get; set; } = string.Empty;
    }

    public class TapsiCreateItemResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}
