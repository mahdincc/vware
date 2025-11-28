using System.Text.Json.Serialization;

namespace TapsiShop.ItemCreator.Models
{
    public class TapsiCreateItemsResponse
    {
        [JsonPropertyName("data")]
        public TapsiCreateItemsResponseData? Data { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("messages")]
        public List<TapsiCreateItemMessage> Messages { get; set; } = new();
    }

    public class TapsiCreateItemsResponseData
    {
        [JsonPropertyName("failedToCloneProductsIdList")]
        public List<string>? FailedToCloneProductsIdList { get; set; }

        [JsonPropertyName("successfullyCloneProductsIdList")]
        public List<string>? SuccessfullyCloneProductsIdList { get; set; }

        [JsonPropertyName("exceptionsMessages")]
        public string? ExceptionsMessages { get; set; }
    }

    public class TapsiCreateItemMessage
    {
        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("type")]
        public int? Type { get; set; }
    }
}
