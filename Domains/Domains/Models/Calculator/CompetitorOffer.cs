using System.Text.Json.Serialization;

namespace Domains.Models.Calculator;

/// <summary>
/// Represents a competitor's offer on a SnappShop product variant.
/// Stored as JSON in SnappShopOfferSnapshot.CompetitorsJson.
/// </summary>
public class CompetitorOffer
{
    /// <summary>
    /// Seller/vendor name.
    /// </summary>
    [JsonPropertyName("sellerName")]
    public string SellerName { get; set; } = string.Empty;

    /// <summary>
    /// Seller/vendor ID from SnappShop.
    /// </summary>
    [JsonPropertyName("sellerId")]
    public string? SellerId { get; set; }

    /// <summary>
    /// Offer price in Toman.
    /// </summary>
    [JsonPropertyName("price")]
    public decimal Price { get; set; }

    /// <summary>
    /// Special/discounted price if applicable.
    /// </summary>
    [JsonPropertyName("specialPrice")]
    public decimal? SpecialPrice { get; set; }

    /// <summary>
    /// Normalized delivery type: Standard, Economical, or Express.
    /// </summary>
    [JsonPropertyName("deliveryType")]
    public string DeliveryType { get; set; } = "Standard";

    /// <summary>
    /// Raw delivery type text from SnappShop (before normalization).
    /// </summary>
    [JsonPropertyName("deliveryTypeRaw")]
    public string? DeliveryTypeRaw { get; set; }

    /// <summary>
    /// Whether the seller has stock available.
    /// </summary>
    [JsonPropertyName("inStock")]
    public bool InStock { get; set; }

    /// <summary>
    /// Stock quantity if available.
    /// </summary>
    [JsonPropertyName("stockQuantity")]
    public int? StockQuantity { get; set; }

    /// <summary>
    /// Whether this seller is the BuyBox winner (from SnappShop IsInBox field).
    /// </summary>
    [JsonPropertyName("isInBox")]
    public bool IsInBox { get; set; }

    /// <summary>
    /// Seller's rank/position on the product page (1 = top).
    /// </summary>
    [JsonPropertyName("sellerRank")]
    public int? SellerRank { get; set; }

    /// <summary>
    /// Seller's rating/score.
    /// </summary>
    [JsonPropertyName("sellerRating")]
    public string? SellerRating { get; set; }

    /// <summary>
    /// Whether this is VWare's own offer.
    /// </summary>
    [JsonPropertyName("isVWare")]
    public bool IsVWare { get; set; }
}
