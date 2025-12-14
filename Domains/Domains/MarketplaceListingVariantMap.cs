using System;

namespace Domains
{
    public class MarketplaceListingVariantMap
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid MarketplaceListingId { get; set; }

        public Guid VWareProductVariantId { get; set; }

        public DateTime InsertDateTime { get; set; }

        public virtual MarketplaceListing? MarketplaceListing { get; set; }

        public virtual VWareProductVariant? VWareProductVariant { get; set; }
    }
}
