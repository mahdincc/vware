using System;

namespace Viravin.TapsiShop.Service.Core.Models
{
    public sealed class TapsiPricingInput
    {
        public string? Hsin { get; init; }
        public string Sku { get; init; } = string.Empty;
        public decimal SupplierPriceRial { get; init; }
        public int Stock { get; init; }
        public decimal? DesiredProfitPercent { get; init; }
        public decimal? ShippingCost { get; init; }
        public decimal? AchievedProfitPercent { get; init; }
        public decimal? FinalPriceRial { get; init; }
        public decimal? SpecialPriceRial { get; init; }
    }
}
