using System;
using System.Collections.Generic;
using Domains.Enums;

namespace Domains
{
    public class MarketplaceListing
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string? VendorKey { get; set; }

        public Marketplace Marketplace { get; set; }

        public string ExternalId { get; set; } = string.Empty;

        public string? Sku { get; set; }

        public decimal? CurrentPrice { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsBuyBox { get; set; }

        public int Stock { get; set; }

        public DateTime? LastSyncedAtUtc { get; set; }

        public string? SyncStatus { get; set; }

        public DateTime InsertDateTime { get; set; }

        public virtual MarketplaceListingVariantMap? VariantMap { get; set; }

        public virtual ICollection<ListingPriceDecision> PriceDecisions { get; set; } = new List<ListingPriceDecision>();
    }
}
