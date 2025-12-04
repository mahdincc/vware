namespace TapsiShop.ItemCreator.Models
{
    public sealed class TapsiShopSibling
    {
        public string SimpleProductId { get; init; } = default!;

        public string? Sku { get; init; }

        public string? Title { get; init; }

        public long? Price { get; init; }

        public bool IsCurrent { get; init; }

        public string? VariantSummary { get; init; }
    }
}
