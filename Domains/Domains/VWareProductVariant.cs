using System;
using System.Collections.Generic;

namespace Domains
{
    public class VWareProductVariant
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid ProductId { get; set; }

        public string? ColorKey { get; set; }

        public int? WarrantyMonths { get; set; }

        public string VariantKey { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTime InsertDateTime { get; set; }

        public virtual VWareProduct? Product { get; set; }

        public virtual ICollection<SupplierOffer> SupplierOffers { get; set; } = new List<SupplierOffer>();

        public virtual ICollection<PurchasePriceSnapshot> PurchasePriceSnapshots { get; set; } = new List<PurchasePriceSnapshot>();

        public virtual ICollection<MarketplaceListingVariantMap> MarketplaceListingVariantMaps { get; set; } = new List<MarketplaceListingVariantMap>();
    }
}
