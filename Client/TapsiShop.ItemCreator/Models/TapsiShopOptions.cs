using System.ComponentModel.DataAnnotations;

namespace TapsiShop.ItemCreator.Models
{
    public class TapsiShopOptions
    {
        [Required(AllowEmptyStrings = false)]
        [Url]
        public string BaseUrl { get; set; } = "https://vendorgw.tapsi.shop";

        [Required(AllowEmptyStrings = false)]
        public string ClientName { get; set; } = "vendor.dartil.com";

        [Required(AllowEmptyStrings = false)]
        public string ClientVersion { get; set; } = "0.1.142";

        [Required(AllowEmptyStrings = false)]
        public string VendorToken { get; set; } = string.Empty;

        public string GuestToken { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string Password { get; set; } = string.Empty;

        [Required(AllowEmptyStrings = false)]
        public string StoreId { get; set; } = string.Empty;

        [Range(1, long.MaxValue, ErrorMessage = "DefaultPrice must be greater than zero.")]
        public long DefaultPrice { get; set; }

        public string PublicBaseAddress { get; set; } = "https://qcommercegw.tapsi.shop";

        public string PublicBaseUrl { get; set; } = "https://qcommercegw.tapsi.shop";

        public string PublicSearchPath { get; set; } = "/View/v3/SearchView";

        public string PublicSearchAuthorization { get; set; } = string.Empty;

        public string PublicSearchClientName { get; set; } = "qcommerce.tapsi.shop";

        public string PublicSearchClientVersion { get; set; } = "0.1.38";
    }
}
