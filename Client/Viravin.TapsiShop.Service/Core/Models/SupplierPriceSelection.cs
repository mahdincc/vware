using System;
using System.Collections.Generic;

namespace Viravin.TapsiShop.Service.Core.Models
{
    public sealed class SupplierPriceResult
    {
        public decimal SupplierPriceRial { get; init; }
        public decimal ChosenPriceToman { get; init; }
        public string ChosenSupplierName { get; init; } = string.Empty;
        public IReadOnlyList<SupplierAuditCandidate> Candidates { get; init; } = Array.Empty<SupplierAuditCandidate>();
    }

    public sealed class SupplierAuditCandidate
    {
        public string SupplierName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool LinkPresent { get; set; }
        public bool DbRowsFound { get; set; }
        public decimal? MinPriceToman { get; set; }
        public string? Notes { get; set; }
    }
}
