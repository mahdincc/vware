using Newtonsoft.Json;

namespace Crawler.Models.Shops.SnappshopSeller;

#region Base Response
public class SnappshopApiResponse<T>
{
    [JsonProperty("status")]
    public bool Status { get; set; }

    [JsonProperty("data")]
    public T Data { get; set; } = default!;

    [JsonProperty("meta")]
    public SnappshopMeta? Meta { get; set; }
}

public class SnappshopMeta
{
    [JsonProperty("pagination")]
    public SnappshopPagination? Pagination { get; set; }
}

public class SnappshopPagination
{
    [JsonProperty("total")]
    public int Total { get; set; }

    [JsonProperty("count")]
    public int Count { get; set; }

    [JsonProperty("per_page")]
    public int PerPage { get; set; }

    [JsonProperty("current_page")]
    public int CurrentPage { get; set; }

    [JsonProperty("total_pages")]
    public int TotalPages { get; set; }

    [JsonProperty("links")]
    public SnappshopPaginationLinks? Links { get; set; }
}

public class SnappshopPaginationLinks
{
    [JsonProperty("next")]
    public string? Next { get; set; }

    [JsonProperty("previous")]
    public string? Previous { get; set; }
}
#endregion

#region Seller Info
public class SellerInfoData
{
    [JsonProperty("user")]
    public SellerUser User { get; set; } = new();

    [JsonProperty("vendor_list")]
    public List<SellerVendor> VendorList { get; set; } = new();
}

public class SellerUser
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("first_name")]
    public string FirstName { get; set; } = "";

    [JsonProperty("last_name")]
    public string LastName { get; set; } = "";

    [JsonProperty("mobile")]
    public string Mobile { get; set; } = "";

    [JsonProperty("national_id")]
    public string NationalId { get; set; } = "";

    [JsonProperty("gender")]
    public string Gender { get; set; } = "";

    [JsonProperty("email")]
    public string? Email { get; set; }

    [JsonProperty("has_password")]
    public bool HasPassword { get; set; }

    [JsonProperty("date_of_birth")]
    public string? DateOfBirth { get; set; }
}

public class SellerVendor
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("title_en")]
    public string? TitleEn { get; set; }

    [JsonProperty("type")]
    public string Type { get; set; } = "";

    [JsonProperty("mobile")]
    public string Mobile { get; set; } = "";

    [JsonProperty("inventory_id")]
    public string? InventoryId { get; set; }

    [JsonProperty("cold_start")]
    public bool ColdStart { get; set; }

    [JsonProperty("logo")]
    public string? Logo { get; set; }

    [JsonProperty("delivery_methods_info")]
    public DeliveryMethodsInfo? DeliveryMethodsInfo { get; set; }

    [JsonProperty("deliveries")]
    public List<string> Deliveries { get; set; } = new();

    [JsonProperty("shop_deliveries")]
    public List<string> ShopDeliveries { get; set; } = new();

    [JsonProperty("has_shift_hours")]
    public bool HasShiftHours { get; set; }

    [JsonProperty("has_new_contract")]
    public bool HasNewContract { get; set; }

    [JsonProperty("contract_deadline")]
    public string? ContractDeadline { get; set; }

    [JsonProperty("status")]
    public string Status { get; set; } = "";

    [JsonProperty("feature_flags")]
    public VendorFeatureFlags? FeatureFlags { get; set; }

    [JsonProperty("limiters")]
    public List<object> Limiters { get; set; } = new();

    [JsonProperty("banners")]
    public List<object> Banners { get; set; } = new();
}

public class DeliveryMethodsInfo
{
    [JsonProperty("delivery_type")]
    public string DeliveryType { get; set; } = "";
}

public class VendorFeatureFlags
{
    [JsonProperty("has_direct_cancellation")]
    public bool HasDirectCancellation { get; set; }

    [JsonProperty("has_batch_update")]
    public bool HasBatchUpdate { get; set; }

    [JsonProperty("pop_supported_vendors")]
    public bool PopSupportedVendors { get; set; }

    [JsonProperty("has_vacation_mode")]
    public bool HasVacationMode { get; set; }
}
#endregion

#region Counters
public class CountersData
{
    [JsonProperty("new_orders")]
    public List<OrderCounter>? NewOrders { get; set; }

    [JsonProperty("inbox")]
    public InboxCounter? Inbox { get; set; }
}

public class OrderCounter
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("count")]
    public int Count { get; set; }
}

public class InboxCounter
{
    [JsonProperty("unread")]
    public int Unread { get; set; }
}
#endregion

#region Inventory Product
public class InventoryProduct
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("has_competitive_buy_box")]
    public bool HasCompetitiveBuyBox { get; set; }

    [JsonProperty("vendor_product_info_id")]
    public string VendorProductInfoId { get; set; } = "";

    [JsonProperty("product_id")]
    public string ProductId { get; set; } = "";

    [JsonProperty("parent_product_id")]
    public string ParentProductId { get; set; } = "";

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("parent_product_number")]
    public long ParentProductNumber { get; set; }

    [JsonProperty("sku")]
    public string Sku { get; set; } = "";

    [JsonProperty("active")]
    public bool Active { get; set; }

    [JsonProperty("capacity")]
    public int Capacity { get; set; }

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("warehouse_stock")]
    public int WarehouseStock { get; set; }

    [JsonProperty("is_original")]
    public bool IsOriginal { get; set; }

    [JsonProperty("is_blacklist")]
    public bool IsBlacklist { get; set; }

    [JsonProperty("is_buy_box")]
    public bool IsBuyBox { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("title_en")]
    public string TitleEn { get; set; } = "";

    [JsonProperty("url")]
    public string Url { get; set; } = "";

    [JsonProperty("thumbnail")]
    public string Thumbnail { get; set; } = "";

    [JsonProperty("price")]
    public long Price { get; set; }

    [JsonProperty("warranty")]
    public ProductWarranty? Warranty { get; set; }

    [JsonProperty("promotion")]
    public ProductPromotion? Promotion { get; set; }

    [JsonProperty("discount")]
    public ProductDiscount? Discount { get; set; }

    [JsonProperty("variation_attributes")]
    public List<VariationAttribute> VariationAttributes { get; set; } = new();

    [JsonProperty("created_at")]
    public string CreatedAt { get; set; } = "";

    [JsonProperty("reference_price")]
    public long? ReferencePrice { get; set; }

    [JsonProperty("is_buy_box_adjustment_enabled")]
    public bool IsBuyBoxAdjustmentEnabled { get; set; }

    [JsonProperty("lead_time")]
    public int LeadTime { get; set; }

    [JsonProperty("has_express_delivery")]
    public bool HasExpressDelivery { get; set; }

    [JsonProperty("width")]
    public int Width { get; set; }

    [JsonProperty("height")]
    public int Height { get; set; }

    [JsonProperty("length")]
    public int Length { get; set; }

    [JsonProperty("weight")]
    public int Weight { get; set; }

    [JsonProperty("category")]
    public ProductCategory? Category { get; set; }

    [JsonProperty("brand")]
    public ProductBrand? Brand { get; set; }

    [JsonProperty("is_sbs")]
    public bool IsSbs { get; set; }

    [JsonProperty("is_sbs_vendor")]
    public bool IsSbsVendor { get; set; }

    [JsonProperty("is_heavy_product")]
    public bool IsHeavyProduct { get; set; }

    [JsonProperty("is_heavy")]
    public bool IsHeavy { get; set; }

    [JsonProperty("buy_box")]
    public long? BuyBox { get; set; }
}

public class ProductWarranty
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("company_title")]
    public string CompanyTitle { get; set; } = "";

    [JsonProperty("duration")]
    public string Duration { get; set; } = "";

    [JsonProperty("description")]
    public string Description { get; set; } = "";
}

public class ProductPromotion
{
    [JsonProperty("id")]
    public string? Id { get; set; }

    [JsonProperty("title")]
    public string? Title { get; set; }

    [JsonProperty("discount_percent")]
    public int? DiscountPercent { get; set; }

    [JsonProperty("final_price")]
    public long? FinalPrice { get; set; }
}

public class ProductDiscount
{
    [JsonProperty("id")]
    public string? Id { get; set; }

    [JsonProperty("percent")]
    public int? Percent { get; set; }

    [JsonProperty("final_price")]
    public long? FinalPrice { get; set; }
}

public class VariationAttribute
{
    [JsonProperty("attribute")]
    public AttributeInfo Attribute { get; set; } = new();

    [JsonProperty("value")]
    public AttributeValue Value { get; set; } = new();
}

public class AttributeInfo
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("unit")]
    public string? Unit { get; set; }

    [JsonProperty("swatch_type")]
    public string? SwatchType { get; set; }
}

public class AttributeValue
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("swatch_value")]
    public string? SwatchValue { get; set; }
}

public class ProductCategory
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("is_warranty_required")]
    public bool IsWarrantyRequired { get; set; }

    [JsonProperty("back_color")]
    public string? BackColor { get; set; }
}

public class ProductBrand
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("title_en")]
    public string? TitleEn { get; set; }

    [JsonProperty("back_color")]
    public string? BackColor { get; set; }
}
#endregion

#region Orders
public class Order
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("order_number")]
    public long OrderNumber { get; set; }

    [JsonProperty("status")]
    public string Status { get; set; } = "";

    [JsonProperty("status_label")]
    public string StatusLabel { get; set; } = "";

    [JsonProperty("delivery_type")]
    public string DeliveryType { get; set; } = "";

    [JsonProperty("delivery_type_label")]
    public string DeliveryTypeLabel { get; set; } = "";

    [JsonProperty("created_at")]
    public string CreatedAt { get; set; } = "";

    [JsonProperty("updated_at")]
    public string UpdatedAt { get; set; } = "";

    [JsonProperty("customer")]
    public OrderCustomer? Customer { get; set; }

    [JsonProperty("items")]
    public List<OrderItem> Items { get; set; } = new();

    [JsonProperty("total_price")]
    public long TotalPrice { get; set; }

    [JsonProperty("total_discount")]
    public long TotalDiscount { get; set; }

    [JsonProperty("final_price")]
    public long FinalPrice { get; set; }

    [JsonProperty("shipping_price")]
    public long ShippingPrice { get; set; }

    [JsonProperty("address")]
    public OrderAddress? Address { get; set; }

    [JsonProperty("tracking_code")]
    public string? TrackingCode { get; set; }

    [JsonProperty("shipment_deadline")]
    public string? ShipmentDeadline { get; set; }

    [JsonProperty("is_cancellable")]
    public bool IsCancellable { get; set; }

    [JsonProperty("cancellation_reason")]
    public string? CancellationReason { get; set; }
}

public class OrderCustomer
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("name")]
    public string Name { get; set; } = "";

    [JsonProperty("mobile")]
    public string Mobile { get; set; } = "";
}

public class OrderItem
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("product_id")]
    public string ProductId { get; set; } = "";

    [JsonProperty("product_number")]
    public long ProductNumber { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; } = "";

    [JsonProperty("title_en")]
    public string TitleEn { get; set; } = "";

    [JsonProperty("thumbnail")]
    public string Thumbnail { get; set; } = "";

    [JsonProperty("sku")]
    public string Sku { get; set; } = "";

    [JsonProperty("quantity")]
    public int Quantity { get; set; }

    [JsonProperty("unit_price")]
    public long UnitPrice { get; set; }

    [JsonProperty("total_price")]
    public long TotalPrice { get; set; }

    [JsonProperty("discount")]
    public long Discount { get; set; }

    [JsonProperty("final_price")]
    public long FinalPrice { get; set; }

    [JsonProperty("warranty")]
    public ProductWarranty? Warranty { get; set; }

    [JsonProperty("variation_attributes")]
    public List<VariationAttribute> VariationAttributes { get; set; } = new();

    [JsonProperty("status")]
    public string Status { get; set; } = "";

    [JsonProperty("status_label")]
    public string StatusLabel { get; set; } = "";
}

public class OrderAddress
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("province")]
    public string Province { get; set; } = "";

    [JsonProperty("city")]
    public string City { get; set; } = "";

    [JsonProperty("district")]
    public string? District { get; set; }

    [JsonProperty("address")]
    public string Address { get; set; } = "";

    [JsonProperty("postal_code")]
    public string PostalCode { get; set; } = "";

    [JsonProperty("receiver_name")]
    public string ReceiverName { get; set; } = "";

    [JsonProperty("receiver_mobile")]
    public string ReceiverMobile { get; set; } = "";

    [JsonProperty("lat")]
    public double? Lat { get; set; }

    [JsonProperty("lng")]
    public double? Lng { get; set; }
}
#endregion

#region Shipments
public class Shipment
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("shipment_number")]
    public string ShipmentNumber { get; set; } = "";

    [JsonProperty("status")]
    public string Status { get; set; } = "";

    [JsonProperty("status_label")]
    public string StatusLabel { get; set; } = "";

    [JsonProperty("delivery_type")]
    public string DeliveryType { get; set; } = "";

    [JsonProperty("created_at")]
    public string CreatedAt { get; set; } = "";

    [JsonProperty("shipped_at")]
    public string? ShippedAt { get; set; }

    [JsonProperty("delivered_at")]
    public string? DeliveredAt { get; set; }

    [JsonProperty("tracking_code")]
    public string? TrackingCode { get; set; }

    [JsonProperty("carrier")]
    public string? Carrier { get; set; }

    [JsonProperty("orders")]
    public List<ShipmentOrder> Orders { get; set; } = new();
}

public class ShipmentOrder
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("order_number")]
    public long OrderNumber { get; set; }

    [JsonProperty("items_count")]
    public int ItemsCount { get; set; }
}
#endregion

#region Reports
public class SalesReport
{
    [JsonProperty("date")]
    public string Date { get; set; } = "";

    [JsonProperty("total_orders")]
    public int TotalOrders { get; set; }

    [JsonProperty("total_items")]
    public int TotalItems { get; set; }

    [JsonProperty("total_revenue")]
    public long TotalRevenue { get; set; }

    [JsonProperty("total_discount")]
    public long TotalDiscount { get; set; }

    [JsonProperty("net_revenue")]
    public long NetRevenue { get; set; }

    [JsonProperty("cancelled_orders")]
    public int CancelledOrders { get; set; }

    [JsonProperty("returned_orders")]
    public int ReturnedOrders { get; set; }
}

public class InventoryReport
{
    [JsonProperty("total_products")]
    public int TotalProducts { get; set; }

    [JsonProperty("active_products")]
    public int ActiveProducts { get; set; }

    [JsonProperty("inactive_products")]
    public int InactiveProducts { get; set; }

    [JsonProperty("out_of_stock")]
    public int OutOfStock { get; set; }

    [JsonProperty("low_stock")]
    public int LowStock { get; set; }

    [JsonProperty("buy_box_products")]
    public int BuyBoxProducts { get; set; }

    [JsonProperty("total_stock_value")]
    public long TotalStockValue { get; set; }
}
#endregion

#region WebSocket Messages
public class SnappshopPushMessage
{
    [JsonProperty("type")]
    public string Type { get; set; } = "";

    [JsonProperty("event")]
    public string Event { get; set; } = "";

    [JsonProperty("data")]
    public object? Data { get; set; }

    [JsonProperty("timestamp")]
    public string? Timestamp { get; set; }
}

public class OrderUpdateMessage
{
    [JsonProperty("order_id")]
    public string OrderId { get; set; } = "";

    [JsonProperty("order_number")]
    public long OrderNumber { get; set; }

    [JsonProperty("status")]
    public string Status { get; set; } = "";

    [JsonProperty("delivery_type")]
    public string DeliveryType { get; set; } = "";
}

public class InventoryUpdateMessage
{
    [JsonProperty("product_id")]
    public string ProductId { get; set; } = "";

    [JsonProperty("stock")]
    public int Stock { get; set; }

    [JsonProperty("price")]
    public long Price { get; set; }
}
#endregion

#region HAR Recording
public class HarEntry
{
    public string Url { get; set; } = "";
    public string Method { get; set; } = "";
    public int StatusCode { get; set; }
    public Dictionary<string, string> RequestHeaders { get; set; } = new();
    public Dictionary<string, string> ResponseHeaders { get; set; } = new();
    public string? RequestBody { get; set; }
    public string? ResponseBody { get; set; }
    public string ContentType { get; set; } = "";
    public long ResponseSize { get; set; }
    public DateTime Timestamp { get; set; }
    public double DurationMs { get; set; }
}

public class HarLog
{
    public string Version { get; set; } = "1.2";
    public string Creator { get; set; } = "VWare Snappshop Crawler";
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public List<HarEntry> Entries { get; set; } = new();
}
#endregion

#region Crawl Results
public class SnappshopSellerCrawlResult
{
    public SellerInfoData? SellerInfo { get; set; }
    public List<SellerVendor> Vendors { get; set; } = new();
    public Dictionary<string, List<InventoryProduct>> Inventory { get; set; } = new();
    public Dictionary<string, List<Order>> Orders { get; set; } = new();
    public Dictionary<string, List<Shipment>> Shipments { get; set; } = new();
    public Dictionary<string, CountersData> Counters { get; set; } = new();
    public List<SalesReport> SalesReports { get; set; } = new();
    public InventoryReport? InventoryReport { get; set; }
    public HarLog? HarLog { get; set; }
    public DateTime CrawlStartTime { get; set; }
    public DateTime CrawlEndTime { get; set; }
    public List<string> Errors { get; set; } = new();
}
#endregion
