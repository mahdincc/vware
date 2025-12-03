namespace TapsiShop.ItemCreator.Models
{
    public class TapsiShopOptions
    {
        public string BaseUrl { get; set; } = "https://vendorgw.tapsi.shop";

        public string ClientName { get; set; } = "vendor.dartil.com";

        public string ClientVersion { get; set; } = "0.1.142";

        public string Token { get; set; } = string.Empty;

        public string VendorToken { get; set; } = string.Empty;

        public string GuestToken { get; set; } = string.Empty;

        public string? Username { get; set; }

        public string? Password { get; set; }
    }
}
