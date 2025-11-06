using Newtonsoft.Json;

namespace SnappShopAdmin.Models
{
    public class ApiSuccessResponse<T>
    {
        [JsonProperty("status")]
        public bool Status { get; set; }

        [JsonProperty("data")]
        public T? Data { get; set; }
    }

    #region Error
    public class ApiErrorResponse
    {
        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("code")]
        public int Code { get; set; }

        [JsonProperty("trackId")]
        public string TrackId { get; set; }

        [JsonProperty("status")]
        public bool Status { get; set; }

        [JsonProperty("errors")]
        public List<ApiErrorResponseDetail> Errors { get; set; }
    }

    public class ApiErrorResponseDetail
    {
        [JsonProperty("field_name")]
        public string FieldName { get; set; }

        [JsonProperty("errors")]
        public List<string> ErrorMessages { get; set; }
    }
    #endregion
}
