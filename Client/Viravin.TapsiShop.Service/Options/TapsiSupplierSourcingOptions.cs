using System;
using System.Collections.Generic;

namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiSupplierSourcingOptions
    {
        public bool ExcludeSnappShopAsSupplier { get; set; } = true;

        /// <summary>Strategy used to select among available supplier prices.</summary>
        public string SelectionStrategy { get; set; } = "MinPrice";

        public bool RequireAtLeastOneActiveSupplier { get; set; } = true;

        public Dictionary<string, SupplierToggleOptions> Suppliers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public class SupplierToggleOptions
    {
        public bool IsActive { get; set; } = true;
    }
}
