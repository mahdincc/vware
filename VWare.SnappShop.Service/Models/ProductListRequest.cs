namespace VWare.SnappShop.Service.Models
{
    // Request model accepted by /api/product/list
    public class ProductListRequest
    {
        // Optional: backward-compatible token in body
        public string? token { get; set; }

        // Optional: backward-compatible userAgent in body
        public string? userAgent { get; set; }

        // Optional: shopCode; default to configured options.ShopCode in controller if missing
        public string? shopCode { get; set; }

        // The actual model payload expected by Snappshop (keep as JsonElement to be flexible)
        public System.Text.Json.JsonElement? model { get; set; }
    }
}