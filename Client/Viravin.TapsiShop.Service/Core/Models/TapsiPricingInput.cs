using System;
using System.Collections.Generic;
using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Core.Models
{
    public sealed class TapsiPricingInput
    {
        public string? Hsin { get; init; }
        public string Sku { get; init; } = string.Empty;
        public string? RawCategoryName { get; init; }
        public string? NormalizedCategoryName { get; init; }
        public string CategoryKey { get; init; } = string.Empty;
        public CategoryPricingProfile CategoryProfile { get; init; } = new();
        public IReadOnlyList<SupplierAuditCandidate> SupplierCandidates { get; init; } = Array.Empty<SupplierAuditCandidate>();
        public string ChosenSupplierName { get; init; } = string.Empty;
        public decimal? ChosenSupplierPriceToman { get; init; }
        public decimal SupplierPriceRial { get; init; }
        public int Stock { get; init; }
        public decimal? DesiredProfitPercent { get; init; }
        public decimal? ShippingCost { get; init; }
        public decimal? AchievedProfitPercent { get; init; }
        public decimal? FinalPriceRial { get; init; }
        public decimal? SpecialPriceRial { get; init; }
    }
}
