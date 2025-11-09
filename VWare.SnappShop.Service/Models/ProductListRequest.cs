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

        // Optional: explicit page override. Snappshop always returns 20 items per page; pageSize is ignored.
        public int? page { get; set; }

        // Legacy payload from earlier POST contract. Only the "page" property is respected now.
        public System.Text.Json.JsonElement? model { get; set; }
    }
}
