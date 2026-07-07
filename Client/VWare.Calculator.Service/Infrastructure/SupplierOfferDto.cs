using System;
using Domains.Enums;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// DTO representing a supplier offer from the new SupplierOffers table.
    /// Used by SupplierOfferReader to return query results to Price.cs.
    /// </summary>
    public class SupplierOfferDto
    {
        public Guid Id { get; set; }
        public Guid VWareProductVariantId { get; set; }
        public Shop Shop { get; set; }
        public string Link { get; set; } = string.Empty;
        public string? ColorRaw { get; set; }
        public string? VariantColorKey { get; set; }
        public string? WarrantyRaw { get; set; }
        public decimal Price { get; set; }
        public decimal? PriceWithDiscount { get; set; }
        public bool IsInBox { get; set; }
        public bool CanGetBox { get; set; }
        public string? StockStatus { get; set; }
        public string? Status { get; set; }
        public DateTime? LastCrawledAtUtc { get; set; }
    }
}
