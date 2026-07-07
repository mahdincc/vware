using System.Collections.Generic;

namespace TapsiShop.ItemCreator.Models
{
    public class ProductDetailFailure
    {
        public string Hsin { get; set; } = string.Empty;

        public string StoreId { get; set; } = string.Empty;

        public string Reason { get; set; } = string.Empty;

        public bool IsNetworkFailure { get; set; }

        public bool IsGuestTokenMissing { get; set; }
    }

    public class LinkSourceItemProviderResult
    {
        public List<TapsiCreateSourceItem> Items { get; } = new();

        public List<ProductDetailFailure> ProductDetailFailures { get; } = new();
    }
}
