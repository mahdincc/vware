using System;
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

        public bool IsActive { get; set; } = true;

        public DateTime InsertDateTime { get; set; }

        public virtual MarketplaceListingVariantMap? VariantMap { get; set; }
    }
}
