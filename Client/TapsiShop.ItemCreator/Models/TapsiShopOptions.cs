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

        public string GuestToken { get; set; } = string.Empty;

        [Required(AllowEmptyStrings = false)]
        public string VendorUserName { get; set; } = string.Empty;

        [Required(AllowEmptyStrings = false)]
        public string VendorPassword { get; set; } = string.Empty;

        public string? StoreId { get; set; }

        [Range(1, long.MaxValue, ErrorMessage = "DefaultPrice must be greater than zero.")]
        public long DefaultPrice { get; set; }

        public string PublicBaseAddress { get; set; } = "https://qcommercegw.tapsi.shop";

        public string PublicBaseUrl { get; set; } = "https://qcommercegw.tapsi.shop";

        public string PublicSearchPath { get; set; } = "/View/v3/SearchView";

        public string PublicSearchAuthorization { get; set; } = string.Empty;

        public string PublicSearchClientName { get; set; } = "qcommerce.tapsi.shop";

        public string PublicSearchClientVersion { get; set; } = "0.1.38";

        [Range(1, int.MaxValue, ErrorMessage = "SearchPageSize must be greater than zero.")]
        public int SearchPageSize { get; set; } = 54;

        [Range(1, int.MaxValue, ErrorMessage = "MaxSearchPages must be greater than zero.")]
        public int MaxSearchPages { get; set; } = 20;

        [Range(1, int.MaxValue, ErrorMessage = "StorePageSize must be greater than zero.")]
        public int StorePageSize { get; set; } = 20;

        [Range(1, int.MaxValue, ErrorMessage = "MaxStorePages must be greater than zero.")]
        public int MaxStorePages { get; set; } = 50;

        /// <summary>
        /// Markup percentage applied to base price when creating items.
        /// For example, 30 means a 30% markup (multiplier of 1.3).
        /// </summary>
        [Range(0, 1000, ErrorMessage = "MarkupPercent must be between 0 and 1000.")]
        public decimal MarkupPercent { get; set; } = 30m;
    }
}
