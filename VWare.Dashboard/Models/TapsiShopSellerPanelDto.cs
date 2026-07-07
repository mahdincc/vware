using System;
using System.Collections.Generic;

namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Comprehensive TapsiShop Seller Panel data for dashboard display
    /// </summary>
    public class TapsiShopSellerPanelDto
    {
        // === Vendor Info ===
        public string VendorId { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string VendorStatus { get; set; } = "Active";
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;

        // === Inventory KPIs ===
        public int TotalProducts { get; set; }
        public int ActiveProducts { get; set; }
        public int DraftProducts { get; set; }
        public int InStockProducts { get; set; }
        public int OutOfStockProducts { get; set; }
        public int RunningOutProducts { get; set; }
        public int OriginalProducts { get; set; }

        // === Financial KPIs ===
        public decimal TotalInventoryValue { get; set; }
        public decimal AverageProductPrice { get; set; }
        public decimal TotalDiscountValue { get; set; }
        public int HighDiscountProducts { get; set; }

        // === Sales KPIs ===
        public decimal TodaySales { get; set; }
        public decimal WeekSales { get; set; }
        public decimal MonthSales { get; set; }
        public int TodayOrders { get; set; }
        public int WeekOrders { get; set; }
        public int MonthOrders { get; set; }
        public decimal GrowthPercent { get; set; }
        public string GrowthDirection { get; set; } = "stable";

        // === Order KPIs ===
        public int PendingOrders { get; set; }
        public int ProcessingOrders { get; set; }
        public int ShippedOrders { get; set; }
        public int DeliveredOrders { get; set; }
        public int CancelledOrders { get; set; }

        // === API Token KPIs ===
        public int TotalApiTokens { get; set; }
        public int ActiveApiTokens { get; set; }
        public int ExpiredApiTokens { get; set; }

        // === Alerts ===
        public List<TapsiShopAlertDto> Alerts { get; set; } = new();

        // === Top Products ===
        public List<TapsiShopProductSummaryDto> TopProducts { get; set; } = new();
        public List<TapsiShopProductSummaryDto> RunningOutAlerts { get; set; } = new();

        // === Sales Trend ===
        public List<TapsiShopSalesPointDto> SalesTrend { get; set; } = new();

        // === Categories Distribution ===
        public List<TapsiShopCategoryDistributionDto> CategoryDistribution { get; set; } = new();

        // === Metadata ===
        public DateTimeOffset LastSyncUtc { get; set; }
        public DateTimeOffset? NextScheduledSync { get; set; }
        public int SyncErrorCount { get; set; }
        public string? LastSyncError { get; set; }
        public bool IsLive { get; set; }
        public string? Notes { get; set; }
    }

    public class TapsiShopAlertDto
    {
        public string Type { get; set; } = "Info";
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
    }

    public class TapsiShopProductSummaryDto
    {
        public string ProductId { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Sku { get; set; } = string.Empty;
        public string BrandName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal OriginalPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public int Stock { get; set; }
        public bool IsPublished { get; set; }
        public bool IsRunningOut { get; set; }
        public int? SalesCount { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class TapsiShopSalesPointDto
    {
        public DateTimeOffset Date { get; set; }
        public decimal SalesAmount { get; set; }
        public int OrderCount { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    public class TapsiShopCategoryDistributionDto
    {
        public string CategoryId { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int ProductCount { get; set; }
        public decimal Percentage { get; set; }
    }

    /// <summary>
    /// Request to refresh TapsiShop seller panel data
    /// </summary>
    public class TapsiShopRefreshRequest
    {
        public string? VendorId { get; set; }
        public bool ForceFullRefresh { get; set; }
        public bool IncludeOrders { get; set; } = true;
        public bool IncludeSalesChart { get; set; } = true;
    }

    /// <summary>
    /// Response from TapsiShop refresh operation
    /// </summary>
    public class TapsiShopRefreshResponse
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public DateTimeOffset StartedAt { get; set; }
        public DateTimeOffset? CompletedAt { get; set; }
        public int ProductsUpdated { get; set; }
        public int OrdersUpdated { get; set; }
        public List<string> Errors { get; set; } = new();
    }

    #region Product Creation DTOs

    /// <summary>
    /// Request to add a new product to vendor's inventory
    /// </summary>
    public class TapsiShopAddProductRequest
    {
        /// <summary>
        /// Source product ID from catalog to clone
        /// </summary>
        public string SourceProductId { get; set; } = string.Empty;

        /// <summary>
        /// Original price in Rials (before discount)
        /// </summary>
        public long OriginalPrice { get; set; }

        /// <summary>
        /// Final selling price in Rials
        /// </summary>
        public long FinalPrice { get; set; }

        /// <summary>
        /// Quantity in stock
        /// </summary>
        public int Quantity { get; set; }

        /// <summary>
        /// Preparation time in hours (default 59)
        /// </summary>
        public int PreparationTimeHours { get; set; } = 59;
    }

    /// <summary>
    /// Response from add product operation
    /// </summary>
    public class TapsiShopAddProductResponse
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public string? NewProductId { get; set; }
        public List<string> Errors { get; set; } = new();
    }

    /// <summary>
    /// Request to update product price/inventory
    /// </summary>
    public class TapsiShopUpdateProductRequest
    {
        public string ProductId { get; set; } = string.Empty;
        public long? OriginalPrice { get; set; }
        public long? FinalPrice { get; set; }
        public int? Inventory { get; set; }
        public string? Sku { get; set; }
    }

    /// <summary>
    /// Response from update product operation
    /// </summary>
    public class TapsiShopUpdateProductResponse
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public List<string> UpdatedProductIds { get; set; } = new();
        public List<string> Errors { get; set; } = new();
    }

    /// <summary>
    /// Catalog search result for finding products to sell
    /// </summary>
    public class TapsiShopCatalogProductDto
    {
        public string ProductId { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public decimal MinPrice { get; set; }
        public decimal MaxPrice { get; set; }
        public int VendorsCount { get; set; }
        public List<TapsiShopProductAttributeDto> Attributes { get; set; } = new();
    }

    /// <summary>
    /// Product attribute (color, size, etc.)
    /// </summary>
    public class TapsiShopProductAttributeDto
    {
        public string AttributeId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string? ColorCode { get; set; }
    }

    /// <summary>
    /// Simple category for dropdown
    /// </summary>
    public class TapsiShopCategoryDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// Simple brand for dropdown
    /// </summary>
    public class TapsiShopBrandDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    #endregion
}
