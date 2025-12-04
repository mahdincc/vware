using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TapsiShop.ItemCreator.Models
{
    public sealed class SiblingsDetailsDto
    {
        [JsonPropertyName("data")]
        public List<SiblingsDataDto> Data { get; set; } = new();

        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("messages")]
        public List<SiblingsMessageDto> Messages { get; set; } = new();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }

    public sealed class SiblingsDataDto
    {
        [JsonPropertyName("productId")]
        public string ProductId { get; set; } = default!;

        [JsonPropertyName("productName")]
        public string ProductName { get; set; } = default!;

        [JsonPropertyName("productDefaultImageUrl")]
        public string? ProductDefaultImageUrl { get; set; }

        [JsonPropertyName("minimumPrice")]
        public decimal MinimumPrice { get; set; }

        [JsonPropertyName("maximumPrice")]
        public decimal MaximumPrice { get; set; }

        [JsonPropertyName("multiplicationEffectiveAttributes")]
        public JsonElement MultiplicationEffectiveAttributes { get; set; }

        [JsonPropertyName("vendorsCount")]
        public int VendorsCount { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }

    public sealed class SiblingsMessageDto
    {
        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("type")]
        public int? Type { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }
}
