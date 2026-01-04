namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiCatalogItem
    {
        public string Sku { get; init; } = string.Empty;
        public decimal OriginalPriceRial { get; init; }
        public decimal FinalPriceRial { get; init; }
        public decimal PriceRial => FinalPriceRial;
        public int Stock { get; init; }
    }
}
