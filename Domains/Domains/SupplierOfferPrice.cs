using System;

namespace Domains
{
    public class SupplierOfferPrice
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string SupplierName { get; set; } = string.Empty;

        public string SupplierUrl { get; set; } = string.Empty;

        public string ColorKey { get; set; } = string.Empty;

        public int? WarrantyMonths { get; set; }

        public decimal? Price { get; set; }

        public string? Currency { get; set; }

        public DateTime LastCrawledAtUtc { get; set; }

        public string Status { get; set; } = string.Empty;

        public string? StatusDetail { get; set; }

        public string? EvidenceHash { get; set; }
    }
}
