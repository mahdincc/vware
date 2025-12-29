namespace VWare.Calculator.Service.Infrastructure;

/// <summary>
/// Builds normalized variant keys for SnappShop products.
/// The canonical key is: SnappShopProductId|ColorNormalized
/// </summary>
public static class VariantKeyBuilder
{
    /// <summary>
    /// Builds a canonical variant key from product ID and color.
    /// Uses ColorAliasDictionary to normalize colors before building the key.
    /// </summary>
    /// <param name="snappShopProductId">The SnappShop product ID.</param>
    /// <param name="colorRaw">The raw color string from SnappShop.</param>
    /// <returns>Canonical key in format: productId|normalizedColor</returns>
    public static string Build(string? snappShopProductId, string? colorRaw)
    {
        var normalizedColor = NormalizeColor(colorRaw);
        var productId = string.IsNullOrWhiteSpace(snappShopProductId) ? "unknown" : snappShopProductId.Trim();

        return $"{productId}|{normalizedColor}";
    }

    /// <summary>
    /// Normalizes a raw color string using the ColorAliasDictionary.
    /// Finds the canonical color name that the raw color maps to.
    /// </summary>
    /// <param name="colorRaw">The raw color string from SnappShop.</param>
    /// <returns>Normalized color name, or the original if no match found.</returns>
    public static string NormalizeColor(string? colorRaw)
    {
        if (string.IsNullOrWhiteSpace(colorRaw))
            return "بدون رنگ";

        var color = colorRaw.Trim();

        // First check if it's already a canonical color (a key in the dictionary)
        if (ColorAliasDictionary.Aliases.ContainsKey(color))
            return color;

        // Search through all aliases to find the canonical color
        foreach (var (canonicalColor, aliases) in ColorAliasDictionary.Aliases)
        {
            if (aliases.Any(alias =>
                string.Equals(alias, color, StringComparison.OrdinalIgnoreCase) ||
                alias.Contains(color, StringComparison.OrdinalIgnoreCase) ||
                color.Contains(alias, StringComparison.OrdinalIgnoreCase)))
            {
                return canonicalColor;
            }
        }

        // No match found - return original color (lowercase normalized)
        return color;
    }

    /// <summary>
    /// Extracts the product ID from a canonical variant key.
    /// </summary>
    public static string? ExtractProductId(string? variantKey)
    {
        if (string.IsNullOrWhiteSpace(variantKey))
            return null;

        var parts = variantKey.Split('|');
        return parts.Length > 0 ? parts[0] : null;
    }

    /// <summary>
    /// Extracts the normalized color from a canonical variant key.
    /// </summary>
    public static string? ExtractColor(string? variantKey)
    {
        if (string.IsNullOrWhiteSpace(variantKey))
            return null;

        var parts = variantKey.Split('|');
        return parts.Length > 1 ? parts[1] : null;
    }

    /// <summary>
    /// Checks if two variant keys are equivalent (same product and color).
    /// </summary>
    public static bool AreEquivalent(string? key1, string? key2)
    {
        if (string.IsNullOrWhiteSpace(key1) || string.IsNullOrWhiteSpace(key2))
            return false;

        return string.Equals(key1, key2, StringComparison.OrdinalIgnoreCase);
    }
}
