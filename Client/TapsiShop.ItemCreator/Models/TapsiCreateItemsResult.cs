namespace TapsiShop.ItemCreator.Models
{
    public class TapsiCreateItemsResult
    {
        public int StatusCode { get; set; }
        public bool Success { get; set; }
        public string[] FailedToCloneProductsIdList { get; set; } = Array.Empty<string>();
        public string[] SuccessfullyCloneProductsIdList { get; set; } = Array.Empty<string>();
        public string? ExceptionsMessages { get; set; }
        public string[] Messages { get; set; } = Array.Empty<string>();
        public string RawBody { get; set; } = string.Empty;
    }
}
