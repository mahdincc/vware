using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Crawler.Models.Shops.TapsiShopSeller;

#region Authentication

/// <summary>
/// Login request for TapsiShop seller panel
/// </summary>
public class TapsiShopLoginRequest
{
    [JsonProperty("action")]
    public string Action { get; set; } = "hitToken";

    [JsonProperty("grant_type")]
    public string GrantType { get; set; } = "password";

    [JsonProperty("scope")]
    public string Scope { get; set; } = "offline_access";

    [JsonProperty("client_id")]
    public string ClientId { get; set; } = "vendor";

    [JsonProperty("client_secret")]
    public string ClientSecret { get; set; } = "vendorsecret";

    [JsonProperty("username")]
    public string Username { get; set; } = string.Empty;

    [JsonProperty("password")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Login response from TapsiShop
/// </summary>
public class TapsiShopLoginResponse
{
    [JsonProperty("expires_in")]
    public int ExpiresIn { get; set; }

    [JsonProperty("token_type")]
    public string TokenType { get; set; } = "Bearer";

    [JsonProperty("scope")]
    public string Scope { get; set; } = string.Empty;

    [JsonProperty("error")]
    public string? Error { get; set; }

    [JsonProperty("error_description")]
    public string? ErrorDescription { get; set; }
}

/// <summary>
/// CSRF token response
/// </summary>
public class TapsiShopCsrfResponse
{
    [JsonProperty("csrfToken")]
    public string CsrfToken { get; set; } = string.Empty;
}

/// <summary>
/// Session info from auth endpoint
/// </summary>
public class TapsiShopSessionInfo
{
    public string? UserId { get; set; }
    public string? VendorId { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Name { get; set; }
    public List<string> Roles { get; set; } = new();
    public DateTimeOffset? ExpiresAt { get; set; }
}

#endregion

#region API Responses

/// <summary>
/// Standard TapsiShop API response wrapper
/// </summary>
public class TapsiShopApiResponse<T>
{
    [JsonProperty("data")]
    public T? Data { get; set; }

    [JsonProperty("success")]
    public bool Success { get; set; }

    [JsonProperty("messages")]
    public List<string> Messages { get; set; } = new();
}

/// <summary>
/// Paginated response wrapper
/// </summary>
public class TapsiShopPaginatedData<T>
{
    [JsonProperty("pageNumber")]
    public int PageNumber { get; set; }

    [JsonProperty("pageSize")]
    public int PageSize { get; set; }

    [JsonProperty("totalItems")]
    public int TotalItems { get; set; }

    [JsonProperty("items")]
    public List<T> Items { get; set; } = new();

    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalItems / PageSize) : 0;
}

#endregion

#region Products

/// <summary>
/// Request for listing vendor products
/// </summary>
public class TapsiShopProductListRequest
{
    [JsonProperty("pageSize")]
    public int PageSize { get; set; } = 20;

    [JsonProperty("pageNumber")]
    public int PageNumber { get; set; } = 1;

    [JsonProperty("searchQuery")]
    public string SearchQuery { get; set; } = string.Empty;

    [JsonProperty("stateCode")]
    public string? StateCode { get; set; }

    [JsonProperty("categoryId")]
    public string? CategoryId { get; set; }

    [JsonProperty("brandId")]
    public string? BrandId { get; set; }

    [JsonProperty("isExisting")]
    public bool? IsExisting { get; set; }

    [JsonProperty("isRunningOut")]
    public bool? IsRunningOut { get; set; }
}

/// <summary>
/// Product item from vendor's inventory
/// </summary>
public class TapsiShopProduct
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("defaultImage")]
    public string? DefaultImage { get; set; }

    [JsonProperty("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonProperty("originalPrice")]
    public long OriginalPrice { get; set; }

    [JsonProperty("finalPrice")]
    public long FinalPrice { get; set; }

    [JsonProperty("minimalPrice")]
    public long MinimalPrice { get; set; }

    [JsonProperty("productQuantity")]
    public int ProductQuantity { get; set; }

    [JsonProperty("sellerQuantity")]
    public int SellerQuantity { get; set; }

    [JsonProperty("stateCode")]
    public string StateCode { get; set; } = string.Empty;

    [JsonProperty("stateName")]
    public string StateName { get; set; } = string.Empty;

    [JsonProperty("categoryId")]
    public string CategoryId { get; set; } = string.Empty;

    [JsonProperty("rootCategoryId")]
    public string RootCategoryId { get; set; } = string.Empty;

    [JsonProperty("categoryName")]
    public string CategoryName { get; set; } = string.Empty;

    [JsonProperty("brandId")]
    public string BrandId { get; set; } = string.Empty;

    [JsonProperty("brandName")]
    public string BrandName { get; set; } = string.Empty;

    [JsonProperty("isExisting")]
    public bool IsExisting { get; set; }

    [JsonProperty("isNotExisting")]
    public bool IsNotExisting { get; set; }

    [JsonProperty("hasSold")]
    public bool HasSold { get; set; }

    [JsonProperty("hasNotSold")]
    public bool HasNotSold { get; set; }

    [JsonProperty("isRunningOut")]
    public bool IsRunningOut { get; set; }

    [JsonProperty("isNotRunningOut")]
    public bool IsNotRunningOut { get; set; }

    [JsonProperty("originalityType")]
    public int OriginalityType { get; set; }

    [JsonProperty("originalityTypeTitle")]
    public string OriginalityTypeTitle { get; set; } = string.Empty;

    [JsonProperty("isOriginal")]
    public bool IsOriginal { get; set; }

    [JsonProperty("isNotOriginal")]
    public bool IsNotOriginal { get; set; }

    [JsonProperty("type")]
    public int Type { get; set; }

    [JsonProperty("typeTitle")]
    public string TypeTitle { get; set; } = string.Empty;

    [JsonProperty("hasHighDiscount")]
    public bool HasHighDiscount { get; set; }

    [JsonProperty("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonProperty("hsin")]
    public string Hsin { get; set; } = string.Empty;

    [JsonProperty("parentHsin")]
    public string ParentHsin { get; set; } = string.Empty;

    [JsonProperty("vendorId")]
    public string VendorId { get; set; } = string.Empty;

    [JsonProperty("vendorName")]
    public string VendorName { get; set; } = string.Empty;

    [JsonProperty("modifiedOn")]
    public DateTimeOffset? ModifiedOn { get; set; }

    [JsonProperty("salesNumber")]
    public int? SalesNumber { get; set; }

    [JsonProperty("preparationTime")]
    public int PreparationTime { get; set; }

    [JsonProperty("isEditable")]
    public bool IsEditable { get; set; }

    // Computed properties
    public bool IsPublished => StateCode == "3";
    public bool IsDraft => StateCode == "1";
    public bool InStock => ProductQuantity > 0 || SellerQuantity > 0;
    public int EffectiveStock => SellerQuantity >= 0 ? SellerQuantity : ProductQuantity;
    public decimal DiscountAmount => OriginalPrice - FinalPrice;
    public string FullImageUrl => !string.IsNullOrEmpty(DefaultImage)
        ? $"https://cdn.tapsi.shop{DefaultImage}"
        : string.Empty;
}

/// <summary>
/// Bulk stock update request
/// </summary>
public class TapsiShopBulkStockUpdateRequest
{
    [JsonProperty("items")]
    public List<TapsiShopStockUpdateItem> Items { get; set; } = new();
}

public class TapsiShopStockUpdateItem
{
    [JsonProperty("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonProperty("quantity")]
    public int Quantity { get; set; }
}

/// <summary>
/// Product siblings/variants details
/// </summary>
public class TapsiShopProductSibling
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonProperty("price")]
    public long Price { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("attributes")]
    public Dictionary<string, string> Attributes { get; set; } = new();
}

#endregion

#region Orders

/// <summary>
/// Order from TapsiShop seller panel
/// </summary>
public class TapsiShopOrder
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("orderNumber")]
    public string OrderNumber { get; set; } = string.Empty;

    [JsonProperty("status")]
    public string Status { get; set; } = string.Empty;

    [JsonProperty("statusCode")]
    public int StatusCode { get; set; }

    [JsonProperty("totalAmount")]
    public long TotalAmount { get; set; }

    [JsonProperty("itemCount")]
    public int ItemCount { get; set; }

    [JsonProperty("customerName")]
    public string CustomerName { get; set; } = string.Empty;

    [JsonProperty("customerPhone")]
    public string CustomerPhone { get; set; } = string.Empty;

    [JsonProperty("shippingAddress")]
    public string ShippingAddress { get; set; } = string.Empty;

    [JsonProperty("city")]
    public string City { get; set; } = string.Empty;

    [JsonProperty("province")]
    public string Province { get; set; } = string.Empty;

    [JsonProperty("postalCode")]
    public string PostalCode { get; set; } = string.Empty;

    [JsonProperty("createdAt")]
    public DateTimeOffset CreatedAt { get; set; }

    [JsonProperty("updatedAt")]
    public DateTimeOffset? UpdatedAt { get; set; }

    [JsonProperty("items")]
    public List<TapsiShopOrderItem> Items { get; set; } = new();

    [JsonProperty("pickupDate")]
    public DateTimeOffset? PickupDate { get; set; }

    [JsonProperty("deliveryDate")]
    public DateTimeOffset? DeliveryDate { get; set; }
}

/// <summary>
/// Order item details
/// </summary>
public class TapsiShopOrderItem
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonProperty("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonProperty("sku")]
    public string Sku { get; set; } = string.Empty;

    [JsonProperty("quantity")]
    public int Quantity { get; set; }

    [JsonProperty("unitPrice")]
    public long UnitPrice { get; set; }

    [JsonProperty("totalPrice")]
    public long TotalPrice { get; set; }

    [JsonProperty("imageUrl")]
    public string? ImageUrl { get; set; }
}

/// <summary>
/// Daily pickup orders response
/// </summary>
public class TapsiShopDailyPickup
{
    [JsonProperty("date")]
    public DateTimeOffset Date { get; set; }

    [JsonProperty("orders")]
    public List<TapsiShopOrder> Orders { get; set; } = new();

    [JsonProperty("totalOrders")]
    public int TotalOrders { get; set; }

    [JsonProperty("totalAmount")]
    public long TotalAmount { get; set; }
}

#endregion

#region Categories & Brands

/// <summary>
/// Product category
/// </summary>
public class TapsiShopCategory
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("parentId")]
    public string? ParentId { get; set; }

    [JsonProperty("level")]
    public int Level { get; set; }

    [JsonProperty("isLeaf")]
    public bool IsLeaf { get; set; }

    [JsonProperty("productCount")]
    public int ProductCount { get; set; }

    [JsonProperty("children")]
    public List<TapsiShopCategory> Children { get; set; } = new();
}

/// <summary>
/// Product brand
/// </summary>
public class TapsiShopBrand
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("nameEn")]
    public string? NameEn { get; set; }

    [JsonProperty("logoUrl")]
    public string? LogoUrl { get; set; }

    [JsonProperty("productCount")]
    public int ProductCount { get; set; }
}

#endregion

#region Tokens

/// <summary>
/// API token for vendor access
/// </summary>
public class TapsiShopApiToken
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("remoteIP")]
    public string RemoteIP { get; set; } = string.Empty;

    [JsonProperty("revoked")]
    public bool Revoked { get; set; }

    [JsonProperty("issuedAt")]
    public DateTimeOffset IssuedAt { get; set; }

    [JsonProperty("expiredAt")]
    public DateTimeOffset ExpiredAt { get; set; }

    [JsonProperty("expired")]
    public bool Expired { get; set; }

    [JsonProperty("value")]
    public string? Value { get; set; }

    [JsonProperty("nonExpirable")]
    public bool NonExpirable { get; set; }

    public bool IsValid => !Revoked && !Expired;
}

/// <summary>
/// Create token request
/// </summary>
public class TapsiShopCreateTokenRequest
{
    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("remoteIP")]
    public string? RemoteIP { get; set; }

    [JsonProperty("nonExpirable")]
    public bool NonExpirable { get; set; }

    [JsonProperty("expiresInDays")]
    public int? ExpiresInDays { get; set; }
}

#endregion

#region Sales & Reports

/// <summary>
/// Sales chart data point
/// </summary>
public class TapsiShopSalesDataPoint
{
    [JsonProperty("date")]
    public DateTimeOffset Date { get; set; }

    [JsonProperty("salesAmount")]
    public long SalesAmount { get; set; }

    [JsonProperty("orderCount")]
    public int OrderCount { get; set; }

    [JsonProperty("itemsSold")]
    public int ItemsSold { get; set; }
}

/// <summary>
/// Sales chart response
/// </summary>
public class TapsiShopSalesChart
{
    [JsonProperty("dateRange")]
    public int DateRange { get; set; }

    [JsonProperty("totalSales")]
    public long TotalSales { get; set; }

    [JsonProperty("totalOrders")]
    public int TotalOrders { get; set; }

    [JsonProperty("dataPoints")]
    public List<TapsiShopSalesDataPoint> DataPoints { get; set; } = new();

    [JsonProperty("previousPeriodSales")]
    public long? PreviousPeriodSales { get; set; }

    [JsonProperty("growthPercent")]
    public decimal? GrowthPercent { get; set; }
}

/// <summary>
/// Vendor dashboard summary
/// </summary>
public class TapsiShopDashboardSummary
{
    public TapsiShopSalesChart? SalesChart { get; set; }
    public int TotalProducts { get; set; }
    public int ActiveProducts { get; set; }
    public int InStockProducts { get; set; }
    public int OutOfStockProducts { get; set; }
    public int RunningOutProducts { get; set; }
    public int PendingOrders { get; set; }
    public int TodayOrders { get; set; }
    public long TodaySales { get; set; }
    public DateTimeOffset? LastSync { get; set; }
}

#endregion

#region Vendor Info

/// <summary>
/// Vendor/seller information
/// </summary>
public class TapsiShopVendorInfo
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("email")]
    public string Email { get; set; } = string.Empty;

    [JsonProperty("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonProperty("status")]
    public string Status { get; set; } = string.Empty;

    [JsonProperty("rating")]
    public decimal Rating { get; set; }

    [JsonProperty("reviewCount")]
    public int ReviewCount { get; set; }

    [JsonProperty("createdAt")]
    public DateTimeOffset CreatedAt { get; set; }

    [JsonProperty("roles")]
    public List<string> Roles { get; set; } = new();
}

/// <summary>
/// User extra data
/// </summary>
public class TapsiShopUserExtraData
{
    [JsonProperty("vendorId")]
    public string VendorId { get; set; } = string.Empty;

    [JsonProperty("vendorName")]
    public string VendorName { get; set; } = string.Empty;

    [JsonProperty("isAdvocate")]
    public bool IsAdvocate { get; set; }

    [JsonProperty("panelType")]
    public string PanelType { get; set; } = "seller";
}

/// <summary>
/// Holiday dates for working calendar
/// </summary>
public class TapsiShopHolidayDate
{
    [JsonProperty("date")]
    public DateTimeOffset Date { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; } = string.Empty;

    [JsonProperty("isHoliday")]
    public bool IsHoliday { get; set; }
}

#endregion

#region MQTT/Real-time

/// <summary>
/// MQTT credentials response (encrypted)
/// </summary>
public class TapsiShopMqttCredentials
{
    [JsonProperty("iv")]
    public string Iv { get; set; } = string.Empty;

    [JsonProperty("data")]
    public string Data { get; set; } = string.Empty;
}

/// <summary>
/// Decrypted MQTT connection info
/// </summary>
public class TapsiShopMqttConnectionInfo
{
    public string BrokerUrl { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public List<string> Topics { get; set; } = new();
}

#endregion

#region Workflow

/// <summary>
/// Workflow state machine state
/// </summary>
public class TapsiShopWorkflowState
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("code")]
    public string Code { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("description")]
    public string? Description { get; set; }

    [JsonProperty("transitions")]
    public List<TapsiShopWorkflowTransition> Transitions { get; set; } = new();
}

/// <summary>
/// State transition
/// </summary>
public class TapsiShopWorkflowTransition
{
    [JsonProperty("toState")]
    public string ToState { get; set; } = string.Empty;

    [JsonProperty("action")]
    public string Action { get; set; } = string.Empty;

    [JsonProperty("label")]
    public string Label { get; set; } = string.Empty;
}

#endregion

#region Product Creation/Management

/// <summary>
/// Request to add product to vendor's inventory ("I want to sell this too")
/// POST /Web/Catalog/vendors/wants-sell-too
/// </summary>
public class TapsiShopWantsSellTooRequest
{
    [JsonProperty("items")]
    public List<TapsiShopWantsSellTooItem> Items { get; set; } = new();
}

/// <summary>
/// Single item for wants-sell-too request
/// </summary>
public class TapsiShopWantsSellTooItem
{
    /// <summary>
    /// The ID of the existing product in catalog to clone/add
    /// </summary>
    [JsonProperty("sourceSimpleProductId")]
    public string SourceSimpleProductId { get; set; } = string.Empty;

    /// <summary>
    /// Original price in Rials (before discount)
    /// </summary>
    [JsonProperty("originalPrice")]
    public long OriginalPrice { get; set; }

    /// <summary>
    /// Final selling price in Rials
    /// </summary>
    [JsonProperty("finalPrice")]
    public long FinalPrice { get; set; }

    /// <summary>
    /// Quantity in stock
    /// </summary>
    [JsonProperty("onHandQty")]
    public int OnHandQty { get; set; }

    /// <summary>
    /// Preparation time in hours (default 59)
    /// </summary>
    [JsonProperty("preparationTimeOnHourlyBasis")]
    public int PreparationTimeOnHourlyBasis { get; set; } = 59;

    /// <summary>
    /// Additional attribute values for variants (color, size, etc.)
    /// </summary>
    [JsonProperty("newMultiplicationEffectiveAttributesValues")]
    public Dictionary<string, string> NewMultiplicationEffectiveAttributesValues { get; set; } = new();

    /// <summary>
    /// Optional client-side product ID for reference
    /// </summary>
    [JsonProperty("clientProductId")]
    public string ClientProductId { get; set; } = string.Empty;
}

/// <summary>
/// Response from wants-sell-too endpoint
/// </summary>
public class TapsiShopWantsSellTooResponse
{
    [JsonProperty("failedToCloneProductsIdList")]
    public List<string> FailedToCloneProductsIdList { get; set; } = new();

    [JsonProperty("successfullyCloneProductsIdList")]
    public List<string> SuccessfullyCloneProductsIdList { get; set; } = new();

    [JsonProperty("exceptionsMessages")]
    public string ExceptionsMessages { get; set; } = string.Empty;
}

/// <summary>
/// Request for bulk updating products (price, inventory, SKU)
/// PUT /Web/Catalog/vendors/bulk-update
/// </summary>
public class TapsiShopBulkUpdateRequest
{
    [JsonProperty("productsInventoryPrice")]
    public List<TapsiShopBulkUpdateItem> ProductsInventoryPrice { get; set; } = new();
}

/// <summary>
/// Single item for bulk update
/// </summary>
public class TapsiShopBulkUpdateItem
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("inventory")]
    public string Inventory { get; set; } = "0";

    [JsonProperty("finalPrice")]
    public string FinalPrice { get; set; } = "0";

    [JsonProperty("originalPrice")]
    public string OriginalPrice { get; set; } = "0";

    [JsonProperty("changedFinalPrice")]
    public bool ChangedFinalPrice { get; set; }

    [JsonProperty("changedInventory")]
    public bool ChangedInventory { get; set; }

    [JsonProperty("changedOriginalPrice")]
    public bool ChangedOriginalPrice { get; set; }

    [JsonProperty("changedSku")]
    public bool ChangedSku { get; set; }

    [JsonProperty("possibilityOfEditing")]
    public int PossibilityOfEditing { get; set; } = 1;

    [JsonProperty("sku")]
    public string Sku { get; set; } = string.Empty;
}

/// <summary>
/// Response from bulk update endpoint
/// </summary>
public class TapsiShopBulkUpdateResponse
{
    [JsonProperty("possibileEditProductResult")]
    public List<TapsiShopEditResult> PossibleEditProductResult { get; set; } = new();

    [JsonProperty("notPossibileEditProductResult")]
    public List<TapsiShopEditResult> NotPossibleEditProductResult { get; set; } = new();

    [JsonProperty("countOfPossibileEdit")]
    public int CountOfPossibleEdit { get; set; }
}

/// <summary>
/// Result of edit operation
/// </summary>
public class TapsiShopEditResult
{
    [JsonProperty("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonProperty("message")]
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Catalog product search result (for finding products to sell)
/// </summary>
public class TapsiShopCatalogSearchResult
{
    [JsonProperty("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonProperty("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonProperty("productDefaultImageUrl")]
    public string ProductDefaultImageUrl { get; set; } = string.Empty;

    [JsonProperty("minimumPrice")]
    public decimal MinimumPrice { get; set; }

    [JsonProperty("maximumPrice")]
    public decimal MaximumPrice { get; set; }

    [JsonProperty("multiplicationEffectiveAttributes")]
    public List<TapsiShopProductAttribute> MultiplicationEffectiveAttributes { get; set; } = new();

    [JsonProperty("vendorsCount")]
    public int VendorsCount { get; set; }

    public string FullImageUrl => !string.IsNullOrEmpty(ProductDefaultImageUrl)
        ? $"https://cdn.tapsi.shop{ProductDefaultImageUrl}"
        : string.Empty;
}

/// <summary>
/// Product attribute (color, size, etc.)
/// </summary>
public class TapsiShopProductAttribute
{
    [JsonProperty("attributeId")]
    public string AttributeId { get; set; } = string.Empty;

    [JsonProperty("categoryAttributeName")]
    public string CategoryAttributeName { get; set; } = string.Empty;

    [JsonProperty("values")]
    public string Values { get; set; } = string.Empty;

    [JsonProperty("colorCode")]
    public string? ColorCode { get; set; }
}

/// <summary>
/// Simple category item from root-categories endpoint
/// </summary>
public class TapsiShopSimpleCategory
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Simple brand item from products/brands endpoint
/// </summary>
public class TapsiShopSimpleBrand
{
    [JsonProperty("id")]
    public string Id { get; set; } = string.Empty;

    [JsonProperty("title")]
    public string Title { get; set; } = string.Empty;
}

/// <summary>
/// Items wrapper for categories/brands response
/// </summary>
public class TapsiShopItemsWrapper<T>
{
    [JsonProperty("items")]
    public List<T> Items { get; set; } = new();
}

/// <summary>
/// Product search request for catalog search
/// </summary>
public class TapsiShopCatalogSearchRequest
{
    [JsonProperty("searchQuery")]
    public string SearchQuery { get; set; } = string.Empty;

    [JsonProperty("categoryId")]
    public string? CategoryId { get; set; }

    [JsonProperty("brandId")]
    public string? BrandId { get; set; }

    [JsonProperty("pageSize")]
    public int PageSize { get; set; } = 20;

    [JsonProperty("pageNumber")]
    public int PageNumber { get; set; } = 1;
}

#endregion

#region Crawl Result

/// <summary>
/// Complete crawl result for TapsiShop seller panel
/// </summary>
public class TapsiShopSellerCrawlResult
{
    public TapsiShopVendorInfo? VendorInfo { get; set; }
    public List<TapsiShopProduct> Products { get; set; } = new();
    public List<TapsiShopOrder> Orders { get; set; } = new();
    public List<TapsiShopCategory> Categories { get; set; } = new();
    public List<TapsiShopBrand> Brands { get; set; } = new();
    public List<TapsiShopApiToken> Tokens { get; set; } = new();
    public TapsiShopSalesChart? SalesChart { get; set; }
    public TapsiShopDashboardSummary? DashboardSummary { get; set; }
    public List<TapsiShopDailyPickup> DailyPickups { get; set; } = new();

    public DateTimeOffset CrawlStartTime { get; set; }
    public DateTimeOffset CrawlEndTime { get; set; }
    public List<string> Errors { get; set; } = new();

    // Summary properties
    public int TotalProducts => Products.Count;
    public int ActiveProducts => Products.Count(p => p.IsPublished);
    public int InStockProducts => Products.Count(p => p.InStock);
    public int OutOfStockProducts => Products.Count(p => !p.InStock);
    public int RunningOutProducts => Products.Count(p => p.IsRunningOut);
    public long TotalInventoryValue => Products.Sum(p => (long)p.FinalPrice * p.EffectiveStock);
}

#endregion
