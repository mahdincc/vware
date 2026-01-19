using System.Text.Json.Serialization;

namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Represents a single seller's offer for a product variant in the Buy Box competition.
/// Contains all attributes required for Buy Box selection: price, warranty, shipping, and seller info.
/// </summary>
public class BuyBoxOffer
{
    /// <summary>
    /// Vendor product info ID from SnappShop.
    /// </summary>
    [JsonPropertyName("vendorProductInfoId")]
    public string VendorProductInfoId { get; set; } = string.Empty;

    /// <summary>
    /// Vendor/seller ID from SnappShop.
    /// </summary>
    [JsonPropertyName("vendorId")]
    public string VendorId { get; set; } = string.Empty;

    /// <summary>
    /// Vendor/seller name.
    /// </summary>
    [JsonPropertyName("vendorName")]
    public string VendorName { get; set; } = string.Empty;

    /// <summary>
    /// Base price in Toman (before any discount).
    /// </summary>
    [JsonPropertyName("price")]
    public decimal Price { get; set; }

    /// <summary>
    /// Special/discounted price if applicable (0 or null means no discount).
    /// </summary>
    [JsonPropertyName("specialPrice")]
    public decimal? SpecialPrice { get; set; }

    /// <summary>
    /// Discount percentage applied (0-100).
    /// </summary>
    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    /// <summary>
    /// Stock quantity available.
    /// </summary>
    [JsonPropertyName("stock")]
    public int Stock { get; set; }

    /// <summary>
    /// Warranty ID from SnappShop.
    /// </summary>
    [JsonPropertyName("warrantyId")]
    public string? WarrantyId { get; set; }

    /// <summary>
    /// Warranty name/description.
    /// </summary>
    [JsonPropertyName("warrantyName")]
    public string? WarrantyName { get; set; }

    /// <summary>
    /// Warranty duration in months.
    /// </summary>
    [JsonPropertyName("warrantyMonths")]
    public int? WarrantyMonths { get; set; }

    /// <summary>
    /// Seller rating (excellent, very-good, good, etc.).
    /// </summary>
    [JsonPropertyName("vendorRate")]
    public string? VendorRate { get; set; }

    /// <summary>
    /// Whether Express (ASAP) shipping is enabled.
    /// </summary>
    [JsonPropertyName("hasExpressShipping")]
    public bool HasExpressShipping { get; set; }

    /// <summary>
    /// Whether Standard (Normal) shipping is enabled.
    /// </summary>
    [JsonPropertyName("hasStandardShipping")]
    public bool HasStandardShipping { get; set; }

    /// <summary>
    /// Whether FBM (Fulfillment by Marketplace) is enabled.
    /// </summary>
    [JsonPropertyName("hasFbmShipping")]
    public bool HasFbmShipping { get; set; }

    /// <summary>
    /// FBM percentage (e.g., 50 for 50% faster).
    /// </summary>
    [JsonPropertyName("fbmPercent")]
    public int FbmPercent { get; set; }

    /// <summary>
    /// Whether this is VWare's own offer.
    /// </summary>
    [JsonPropertyName("isVWare")]
    public bool IsVWare { get; set; }

    /// <summary>
    /// Color attribute value ID.
    /// </summary>
    [JsonPropertyName("colorValueId")]
    public string? ColorValueId { get; set; }

    /// <summary>
    /// Color name (Persian).
    /// </summary>
    [JsonPropertyName("colorName")]
    public string? ColorName { get; set; }

    /// <summary>
    /// Variation ID from SnappShop.
    /// </summary>
    [JsonPropertyName("variationId")]
    public string? VariationId { get; set; }

    /// <summary>
    /// Gets the effective price (special price if available, otherwise base price).
    /// </summary>
    public decimal EffectivePrice => (SpecialPrice.HasValue && SpecialPrice.Value > 0) 
        ? SpecialPrice.Value 
        : Price;

    /// <summary>
    /// Whether the offer has stock available.
    /// </summary>
    public bool InStock => Stock > 0;

    /// <summary>
    /// Computed shipping type priority for comparison.
    /// Higher value = better shipping.
    /// Express > FBM > Standard > None
    /// </summary>
    public int ShippingPriority
    {
        get
        {
            if (HasExpressShipping) return 4;
            if (HasFbmShipping) return 3;
            if (HasStandardShipping) return 2;
            return 1;
        }
    }

    /// <summary>
    /// Computed seller rating priority for comparison.
    /// Higher value = better rating.
    /// </summary>
    public int VendorRatePriority
    {
        get
        {
            return VendorRate?.ToLowerInvariant() switch
            {
                "excellent" => 4,
                "very-good" => 3,
                "good" => 2,
                "average" => 1,
                _ => 0
            };
        }
    }
}
