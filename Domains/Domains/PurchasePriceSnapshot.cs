using System;
using Domains.Enums;

namespace Domains
{
    public class PurchasePriceSnapshot
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string? VendorKey { get; set; }

        public Guid VWareProductVariantId { get; set; }

        public Guid? SelectedOfferId { get; set; }

        public decimal PurchasePrice { get; set; }

        public Enums.Shop Shop { get; set; }

        public Guid RunId { get; set; }

        public DateTime InsertDateTime { get; set; }

        public virtual VWareProductVariant? VWareProductVariant { get; set; }

        public virtual SupplierOffer? SelectedOffer { get; set; }
    }
}
