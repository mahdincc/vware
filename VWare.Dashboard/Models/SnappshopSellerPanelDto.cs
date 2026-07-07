using System;
using System.Collections.Generic;

namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Comprehensive Snappshop Seller Panel data for dashboard display
    /// </summary>
    public class SnappshopSellerPanelDto
    {
        // === Vendor Info ===
        public string VendorCode { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string VendorStatus { get; set; } = "Unknown"; // Active, Suspended, Warning
        public decimal Rating { get; set; }
        public int ReviewsCount { get; set; }

        // === Inventory KPIs ===
        public int TotalProducts { get; set; }
        public int ActiveProducts { get; set; }
        public int InStockProducts { get; set; }
        public int OutOfStockProducts { get; set; }
        public int DisabledProducts { get; set; }
        public int InBuyBoxProducts { get; set; }
        public int LostBuyBoxProducts { get; set; }
        public decimal BuyBoxWinRate { get; set; } // Percentage

        // === Financial KPIs ===
        public decimal TotalInventoryValue { get; set; }
        public decimal AverageProductPrice { get; set; }
        public decimal LowestPrice { get; set; }
        public decimal HighestPrice { get; set; }

        // === Orders KPIs ===
        public int TotalOrders { get; set; }
        public int PendingOrders { get; set; }
        public int ProcessingOrders { get; set; }
        public int ShippedOrders { get; set; }
        public int DeliveredOrders { get; set; }
        public int CancelledOrders { get; set; }
        public int ReturnedOrders { get; set; }
        public decimal OrderFulfillmentRate { get; set; } // Percentage

        // === Sales KPIs ===
        public decimal TodaySales { get; set; }
        public decimal WeekSales { get; set; }
        public decimal MonthSales { get; set; }
        public int TodayOrderCount { get; set; }
        public int WeekOrderCount { get; set; }
        public int MonthOrderCount { get; set; }

        // === Competition KPIs ===
        public int ProductsBelowBuyBox { get; set; }
        public int ProductsAboveBuyBox { get; set; }
        public int ProductsAtBuyBox { get; set; }
        public decimal AveragePriceGap { get; set; } // Average difference from BuyBox

        // === Shipment KPIs ===
        public int PendingShipments { get; set; }
        public int ReadyToShipShipments { get; set; }
        public int InTransitShipments { get; set; }
        public int DeliveredShipments { get; set; }

        // === Alerts ===
        public List<SellerPanelAlert> Alerts { get; set; } = new();

        // === Recent Activity ===
        public List<RecentOrderSummary> RecentOrders { get; set; } = new();
        public List<PriceChangeInfo> RecentPriceChanges { get; set; } = new();
        public List<StockAlertInfo> LowStockAlerts { get; set; } = new();

        // === Top Products ===
        public List<TopProductInfo> TopSellingProducts { get; set; } = new();
        public List<TopProductInfo> TopRevenueProducts { get; set; } = new();
        public List<ProductCompetitionInfo> CompetitionRisks { get; set; } = new();

        // === Metadata ===
        public DateTimeOffset LastSyncUtc { get; set; }
        public DateTimeOffset? NextScheduledSync { get; set; }
        public int SyncErrorCount { get; set; }
        public string? LastSyncError { get; set; }
        public bool IsLive { get; set; }
        public string? Notes { get; set; }
    }

    public class SellerPanelAlert
    {
        public string Type { get; set; } = string.Empty; // Warning, Error, Info, Success
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public bool IsDismissed { get; set; }
    }

    public class RecentOrderSummary
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public int ItemCount { get; set; }
        public string CustomerCity { get; set; } = string.Empty;
        public DateTimeOffset OrderDate { get; set; }
    }

    public class PriceChangeInfo
    {
        public string ProductId { get; set; } = string.Empty;
        public string ProductTitle { get; set; } = string.Empty;
        public decimal OldPrice { get; set; }
        public decimal NewPrice { get; set; }
        public decimal ChangePercent { get; set; }
        public DateTimeOffset ChangedAt { get; set; }
        public string ChangeSource { get; set; } = string.Empty; // Manual, Auto, Competitor
    }

    public class StockAlertInfo
    {
        public string ProductId { get; set; } = string.Empty;
        public string ProductTitle { get; set; } = string.Empty;
        public int CurrentStock { get; set; }
        public int MinimumStock { get; set; }
        public decimal DailySalesRate { get; set; }
        public int DaysUntilStockout { get; set; }
    }

    public class TopProductInfo
    {
        public string ProductId { get; set; } = string.Empty;
        public string ProductTitle { get; set; } = string.Empty;
        public string ProductNumber { get; set; } = string.Empty;
        public int UnitsSold { get; set; }
        public decimal Revenue { get; set; }
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public bool InBuyBox { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class ProductCompetitionInfo
    {
        public string ProductId { get; set; } = string.Empty;
        public string ProductTitle { get; set; } = string.Empty;
        public decimal OurPrice { get; set; }
        public decimal BuyBoxPrice { get; set; }
        public decimal PriceGap { get; set; }
        public decimal PriceGapPercent { get; set; }
        public bool WeAreBuyBox { get; set; }
        public string RiskLevel { get; set; } = "Low"; // Low, Medium, High, Critical
        public string? RecommendedAction { get; set; }
    }

    /// <summary>
    /// Request to refresh seller panel data
    /// </summary>
    public class SellerPanelRefreshRequest
    {
        public string? VendorCode { get; set; }
        public bool ForceFullRefresh { get; set; }
        public bool IncludeOrders { get; set; } = true;
        public bool IncludeInventory { get; set; } = true;
        public bool IncludeShipments { get; set; } = true;
        public bool IncludeHistory { get; set; }
        public int HistoryDays { get; set; } = 7;
    }

    /// <summary>
    /// Response from refresh operation
    /// </summary>
    public class SellerPanelRefreshResponse
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public DateTimeOffset StartedAt { get; set; }
        public DateTimeOffset? CompletedAt { get; set; }
        public int ProductsUpdated { get; set; }
        public int OrdersUpdated { get; set; }
        public List<string> Errors { get; set; } = new();
    }

    /// <summary>
    /// Time series data point for charts
    /// </summary>
    public class TimeSeriesDataPoint
    {
        public DateTimeOffset Timestamp { get; set; }
        public decimal Value { get; set; }
        public string? Label { get; set; }
    }

    /// <summary>
    /// Sales trend data for dashboard charts
    /// </summary>
    public class SalesTrendData
    {
        public List<TimeSeriesDataPoint> DailySales { get; set; } = new();
        public List<TimeSeriesDataPoint> DailyOrders { get; set; } = new();
        public List<TimeSeriesDataPoint> AverageOrderValue { get; set; } = new();
        public decimal TrendPercentChange { get; set; }
        public string TrendDirection { get; set; } = "stable"; // up, down, stable
    }

    /// <summary>
    /// Inventory distribution data for pie charts
    /// </summary>
    public class InventoryDistribution
    {
        public int InStock { get; set; }
        public int OutOfStock { get; set; }
        public int LowStock { get; set; }
        public int Disabled { get; set; }
        public int InBuyBox { get; set; }
        public int LostBuyBox { get; set; }
    }
}
