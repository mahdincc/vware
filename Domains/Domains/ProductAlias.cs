using System;

namespace Domains
{
    public class ProductAlias
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid VariantId { get; set; }

        /// <summary>
        /// Source system: "GoogleSheet", "SnappShop", "Digikala", etc.
        /// </summary>
        public string AliasType { get; set; } = string.Empty;

        /// <summary>
        /// The external identifier in the source system.
        /// </summary>
        public string ExternalId { get; set; } = string.Empty;

        public DateTime InsertDateTime { get; set; }

        public virtual VWareProductVariant? Variant { get; set; }
    }
}
