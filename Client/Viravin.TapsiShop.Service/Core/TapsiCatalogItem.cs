namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiCatalogItem
    {
        public string Sku { get; init; } = string.Empty;
        public decimal PriceRial { get; init; }
        public int Stock { get; init; }
    }
}
