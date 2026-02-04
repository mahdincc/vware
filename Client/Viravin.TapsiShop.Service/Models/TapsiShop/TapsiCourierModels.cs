using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viravin.TapsiShop.Service.Models.TapsiShop;

/// <summary>
/// Request body for <c>POST /Web/Hub/vendors/v1/review-courier</c>.
/// Used to approve or reject a courier pickup.
/// </summary>
public sealed class CourierReviewRequest
{
    [JsonPropertyName("pickupCode")]
    public string PickupCode { get; set; } = string.Empty;

    [JsonPropertyName("isAcceptableCourier")]
    public bool IsAcceptableCourier { get; set; }

    [JsonPropertyName("includeShippingBundleProductDetails")]
    public bool IncludeShippingBundleProductDetails { get; set; }
}

/// <summary>
/// Response from <c>GET /Web/Hub/vendors/v1/courier/{pickupCode}</c>
/// and <c>POST /Web/Hub/vendors/v1/review-courier</c>.
/// </summary>
public sealed class CourierInfoResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("data")]
    public CourierInfoData? Data { get; set; }

    [JsonPropertyName("messages")]
    public List<string>? Messages { get; set; }
}

public sealed class CourierInfoData
{
    [JsonPropertyName("courierFirstName")]
    public string? CourierFirstName { get; set; }

    [JsonPropertyName("courierLastName")]
    public string? CourierLastName { get; set; }

    [JsonPropertyName("courierPhoneNumber")]
    public string? CourierPhoneNumber { get; set; }

    [JsonPropertyName("courierNationalCode")]
    public string? CourierNationalCode { get; set; }

    [JsonPropertyName("pickupCode")]
    public string? PickupCode { get; set; }

    [JsonPropertyName("isAcceptableCourier")]
    public bool? IsAcceptableCourier { get; set; }

    [JsonPropertyName("shipments")]
    public List<CourierShipment>? Shipments { get; set; }
}

public sealed class CourierShipment
{
    [JsonPropertyName("shipmentId")]
    public long ShipmentId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("recipientFirstName")]
    public string? RecipientFirstName { get; set; }

    [JsonPropertyName("recipientLastName")]
    public string? RecipientLastName { get; set; }

    [JsonPropertyName("recipientPhoneNumber")]
    public string? RecipientPhoneNumber { get; set; }

    [JsonPropertyName("recipientAddress")]
    public string? RecipientAddress { get; set; }

    [JsonPropertyName("products")]
    public List<CourierShipmentProduct>? Products { get; set; }
}

public sealed class CourierShipmentProduct
{
    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("originalPrice")]
    public long OriginalPrice { get; set; }

    [JsonPropertyName("finalPrice")]
    public long FinalPrice { get; set; }
}

/// <summary>
/// Response from <c>GET /Web/Hub/vendors/v1/vendor-information</c>.
/// Useful as a health check to verify the token is valid and mapped to the correct vendor.
/// </summary>
public sealed class VendorInfoResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("data")]
    public VendorInfoData? Data { get; set; }

    [JsonPropertyName("messages")]
    public List<string>? Messages { get; set; }
}

public sealed class VendorInfoData
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("storeName")]
    public string? StoreName { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }
}
