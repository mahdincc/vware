using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viravin.TapsiShop.Service.Models.TapsiShop;

/// <summary>
/// Inventory change type as documented in the TapsiShop webhook specification (v0.1).
/// </summary>
public enum InventoryChangeType
{
    /// <summary>Stock deducted due to a customer purchase.</summary>
    DeductedDueToPurchase = 1,

    /// <summary>Stock restored due to order cancellation.</summary>
    AddedDueToCancellation = 2
}

/// <summary>
/// Root payload sent by TapsiShop to the vendor webhook endpoint.
/// Validated via the <c>TapsiShop.Hub.Webhook-Authorization</c> header.
/// </summary>
public sealed class TapsiWebhookRequest
{
    [JsonPropertyName("orderDetail")]
    public WebhookOrderDetail? OrderDetail { get; set; }

    [JsonPropertyName("items")]
    public List<WebhookOrderItem> Items { get; set; } = new();
}

/// <summary>
/// Order-level details included in the webhook payload.
/// </summary>
public sealed class WebhookOrderDetail
{
    [JsonPropertyName("orderId")]
    public long OrderId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("createdOnTimestamp")]
    public DateTimeOffset? CreatedOnTimestamp { get; set; }

    [JsonPropertyName("changeType")]
    public int ChangeType { get; set; }

    [JsonPropertyName("customerFirstName")]
    public string? CustomerFirstName { get; set; }

    [JsonPropertyName("customerLastName")]
    public string? CustomerLastName { get; set; }

    [JsonPropertyName("customerPhoneNumber")]
    public string? CustomerPhoneNumber { get; set; }
}

/// <summary>
/// Per-item details within a webhook order notification.
/// </summary>
public sealed class WebhookOrderItem
{
    [JsonPropertyName("requestId")]
    public long RequestId { get; set; }

    [JsonPropertyName("orderItemId")]
    public long OrderItemId { get; set; }

    [JsonPropertyName("tapsiShopProductId")]
    public long TapsiShopProductId { get; set; }

    /// <summary>Vendor SKU (maps to product id in the vendor's system).</summary>
    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    /// <summary>
    /// Negative = purchased (e.g. -1), positive = cancelled (e.g. +1).
    /// </summary>
    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("originalPrice")]
    public long OriginalPrice { get; set; }

    [JsonPropertyName("finalPrice")]
    public long FinalPrice { get; set; }

    [JsonPropertyName("inventoryChangeTypeEnum")]
    public InventoryChangeType InventoryChangeTypeEnum { get; set; }
}

/// <summary>
/// Expected response format for the TapsiShop webhook endpoint.
/// Must return HTTP 200 with this JSON body.
/// </summary>
public sealed class TapsiWebhookResponse
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("succeed")]
    public bool Succeed { get; set; }
}
