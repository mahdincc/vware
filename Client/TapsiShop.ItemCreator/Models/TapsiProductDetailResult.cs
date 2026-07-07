namespace TapsiShop.ItemCreator.Models
{
    public class TapsiProductDetailResult
    {
        public bool IsSuccess { get; set; }

        public bool IsNetworkFailure { get; set; }

        public string? Error { get; set; }

        public string? SourceSimpleProductId { get; set; }

        public decimal? BaseFinalPrice { get; set; }

        public bool IsGuestTokenMissing { get; set; }
    }
}
