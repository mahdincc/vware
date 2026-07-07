using System;

namespace Domains
{
    /// <summary>
    /// Tracks which SnappShop products were successfully priced in Calculator runs.
    /// Used for incremental inventory reset - only reset products that lost prices.
    /// </summary>
    public class CalculatorSuccessTracking
    {
        public long Id { get; set; }

        /// <summary>
        /// SnappShop ProductId (e.g., "zzm4Yl")
        /// </summary>
        public string SnappShopProductId { get; set; } = string.Empty;

        /// <summary>
        /// When this product was last successfully priced
        /// </summary>
        public DateTime LastSuccessAtUtc { get; set; }

        /// <summary>
        /// The price that was set
        /// </summary>
        public decimal? LastPrice { get; set; }

        /// <summary>
        /// Which supplier provided the best price
        /// </summary>
        public string? LastSupplierKey { get; set; }

        /// <summary>
        /// Calculator run ID for traceability
        /// </summary>
        public Guid? CalculatorRunId { get; set; }
    }
}
