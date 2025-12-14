using System;
using System.Collections.Generic;
using Domains.Enums;

namespace Domains
{
    public class SupplierOffer
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string? VendorKey { get; set; }

        public Guid VWareProductVariantId { get; set; }

        public Enums.Shop Shop { get; set; }

        public string? Seller { get; set; }

        public string Link { get; set; } = string.Empty;

        public string? ColorRaw { get; set; }

        public string? WarrantyRaw { get; set; }

        public decimal Price { get; set; }

        public decimal? PriceWithDiscount { get; set; }

        public bool CanGetBox { get; set; }

        public bool IsInBox { get; set; }

        public Guid? CrawlerRunId { get; set; }

        public DateTime InsertDateTime { get; set; }

        public virtual VWareProductVariant? VWareProductVariant { get; set; }

        public virtual ICollection<PurchasePriceSnapshot> PurchasePriceSnapshots { get; set; } = new List<PurchasePriceSnapshot>();
    }
}
