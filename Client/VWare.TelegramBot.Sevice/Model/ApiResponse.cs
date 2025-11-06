using Newtonsoft.Json;

namespace VWare.TelegramBot.Service.Model
{
    public class ApiResponse<T>
    {
        [JsonProperty("value")]
        public T? Value { get; set; }

        [JsonProperty("isFailed")]
        public bool IsFailed { get; set; }

        [JsonProperty("isSuccess")]
        public bool IsSuccess { get; set; }

        [JsonProperty("errors")]
        public IEnumerable<string> Errors { get; set; }

        [JsonProperty("successes")]
        public IEnumerable<string> Successes { get; set; }
    }
}
