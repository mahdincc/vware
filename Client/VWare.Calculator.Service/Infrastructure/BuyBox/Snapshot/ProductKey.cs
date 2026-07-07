namespace VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;

/// <summary>
/// Uniquely identifies a product variant for snapshot retrieval.
/// </summary>
public record ProductKey
{
    /// <summary>
    /// The SnappShop product ID.
    /// </summary>
    public required string SnappShopProductId { get; init; }

    /// <summary>
    /// Optional color name for variant filtering.
    /// </summary>
    public string? ColorName { get; init; }

    /// <summary>
    /// Optional variation ID for direct variant matching.
    /// </summary>
    public string? VariationId { get; init; }

    /// <summary>
    /// Builds the canonical variant key using VariantKeyBuilder.
    /// Format: productId|normalizedColor
    /// </summary>
    public string VariantKey => VariantKeyBuilder.Build(SnappShopProductId, ColorName);

    /// <summary>
    /// Creates a ProductKey from a product ID only.
    /// </summary>
    public static ProductKey FromProductId(string productId) => new()
    {
        SnappShopProductId = productId
    };

    /// <summary>
    /// Creates a ProductKey with product ID and color.
    /// </summary>
    public static ProductKey FromProductAndColor(string productId, string colorName) => new()
    {
        SnappShopProductId = productId,
        ColorName = colorName
    };

    /// <summary>
    /// Creates a ProductKey with product ID and variation ID.
    /// </summary>
    public static ProductKey FromProductAndVariation(string productId, string variationId) => new()
    {
        SnappShopProductId = productId,
        VariationId = variationId
    };
}
