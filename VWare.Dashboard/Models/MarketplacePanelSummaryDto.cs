using System;

namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Aggregated marketplace panel KPIs (SnappShop / TapsiShop).
    /// </summary>
    public class MarketplacePanelSummaryDto
    {
        public string PanelName { get; set; } = string.Empty;
        public int TotalProducts { get; set; }
        public int ActiveProducts { get; set; }
        public int InStockProducts { get; set; }
        public int OutOfStockProducts { get; set; }
        public int DisabledProducts { get; set; }
        public DateTime? LastSyncUtc { get; set; }
        public string? Notes { get; set; }
    }
}
