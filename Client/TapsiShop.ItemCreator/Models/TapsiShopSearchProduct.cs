namespace TapsiShop.ItemCreator.Models
{
    public sealed class TapsiShopSearchProduct
    {
        public string SimpleProductId { get; init; } = string.Empty;

        public string? Name { get; init; }

        public long? FinalPrice { get; init; }

        public string? CategoryId { get; init; }

        public string? CategoryName { get; init; }
    }
}
