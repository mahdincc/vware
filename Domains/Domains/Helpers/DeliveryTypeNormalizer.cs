namespace Domains.Helpers;

/// <summary>
/// Centralized normalizer for SnappShop delivery types.
/// Maps raw Persian delivery strings to standardized values.
/// </summary>
public static class DeliveryTypeNormalizer
{
    /// <summary>
    /// Standard delivery type (عادی).
    /// </summary>
    public const string Standard = "Standard";

    /// <summary>
    /// Express delivery type (اکسپرس/فوری).
    /// </summary>
    public const string Express = "Express";

    /// <summary>
    /// Economical delivery type (به صرفه/اقتصادی).
    /// </summary>
    public const string Economical = "Economical";

    /// <summary>
    /// Unknown delivery type.
    /// </summary>
    public const string Unknown = "Unknown";

    // Express keywords
    private static readonly string[] ExpressKeywords =
    {
        "اکسپرس",
        "express",
        "فوری",
        "asap",
        "سریع"
    };

    // Standard keywords
    private static readonly string[] StandardKeywords =
    {
        "عادی",
        "standard",
        "normal",
        "معمولی"
    };

    // Economical keywords
    private static readonly string[] EconomicalKeywords =
    {
        "به صرفه",
        "بسرفه",
        "اقتصادی",
        "economical",
        "economy",
        "ارزان"
    };

    /// <summary>
    /// Normalizes a raw delivery type string to a standardized value.
    /// Returns the first matching type if multiple keywords are present.
    /// Priority: Express > Standard > Economical > Unknown
    /// </summary>
    /// <param name="rawDeliveryType">Raw delivery type string from SnappShop.</param>
    /// <returns>Normalized delivery type: Standard, Express, Economical, or Unknown.</returns>
    public static string Normalize(string? rawDeliveryType)
    {
        if (string.IsNullOrWhiteSpace(rawDeliveryType))
            return Unknown;

        var lower = rawDeliveryType.Trim().ToLowerInvariant();

        // Check Express first (highest priority)
        foreach (var keyword in ExpressKeywords)
        {
            if (lower.Contains(keyword.ToLowerInvariant()))
                return Express;
        }

        // Check Standard
        foreach (var keyword in StandardKeywords)
        {
            if (lower.Contains(keyword.ToLowerInvariant()))
                return Standard;
        }

        // Check Economical
        foreach (var keyword in EconomicalKeywords)
        {
            if (lower.Contains(keyword.ToLowerInvariant()))
                return Economical;
        }

        return Unknown;
    }

    /// <summary>
    /// Parses combined delivery type text (e.g., "اکسپرس - عادی") and returns all detected types.
    /// </summary>
    /// <param name="rawDeliveryType">Raw delivery type string from SnappShop.</param>
    /// <returns>List of normalized delivery types found in the string.</returns>
    public static List<string> ParseAll(string? rawDeliveryType)
    {
        var result = new List<string>();

        if (string.IsNullOrWhiteSpace(rawDeliveryType))
            return result;

        var lower = rawDeliveryType.Trim().ToLowerInvariant();

        // Check all types
        foreach (var keyword in ExpressKeywords)
        {
            if (lower.Contains(keyword.ToLowerInvariant()) && !result.Contains(Express))
            {
                result.Add(Express);
                break;
            }
        }

        foreach (var keyword in StandardKeywords)
        {
            if (lower.Contains(keyword.ToLowerInvariant()) && !result.Contains(Standard))
            {
                result.Add(Standard);
                break;
            }
        }

        foreach (var keyword in EconomicalKeywords)
        {
            if (lower.Contains(keyword.ToLowerInvariant()) && !result.Contains(Economical))
            {
                result.Add(Economical);
                break;
            }
        }

        return result;
    }

    /// <summary>
    /// Determines if a delivery type string contains Express delivery.
    /// </summary>
    public static bool HasExpress(string? rawDeliveryType)
    {
        if (string.IsNullOrWhiteSpace(rawDeliveryType))
            return false;

        var lower = rawDeliveryType.Trim().ToLowerInvariant();
        return ExpressKeywords.Any(k => lower.Contains(k.ToLowerInvariant()));
    }

    /// <summary>
    /// Determines if a delivery type string contains Standard delivery.
    /// </summary>
    public static bool HasStandard(string? rawDeliveryType)
    {
        if (string.IsNullOrWhiteSpace(rawDeliveryType))
            return false;

        var lower = rawDeliveryType.Trim().ToLowerInvariant();
        return StandardKeywords.Any(k => lower.Contains(k.ToLowerInvariant()));
    }

    /// <summary>
    /// Determines if a delivery type string contains Economical delivery.
    /// </summary>
    public static bool HasEconomical(string? rawDeliveryType)
    {
        if (string.IsNullOrWhiteSpace(rawDeliveryType))
            return false;

        var lower = rawDeliveryType.Trim().ToLowerInvariant();
        return EconomicalKeywords.Any(k => lower.Contains(k.ToLowerInvariant()));
    }

    /// <summary>
    /// Normalizes from SnappShop API shipment object flags.
    /// </summary>
    /// <param name="asapEnabled">Whether ASAP (Express) shipping is enabled.</param>
    /// <param name="normalEnabled">Whether Normal (Standard) shipping is enabled.</param>
    /// <param name="bySellerEnabled">Whether By-Seller shipping is enabled (treated as Economical).</param>
    /// <returns>Primary normalized delivery type (Express takes priority).</returns>
    public static string NormalizeFromFlags(bool asapEnabled, bool normalEnabled, bool bySellerEnabled = false)
    {
        if (asapEnabled)
            return Express;
        if (normalEnabled)
            return Standard;
        if (bySellerEnabled)
            return Economical;

        return Unknown;
    }

    /// <summary>
    /// Builds a combined delivery type string from SnappShop API shipment flags.
    /// </summary>
    public static string BuildFromFlags(bool asapEnabled, bool normalEnabled, bool bySellerEnabled = false)
    {
        var types = new List<string>();

        if (asapEnabled)
            types.Add("اکسپرس");
        if (normalEnabled)
            types.Add("عادی");
        if (bySellerEnabled)
            types.Add("به صرفه");

        return types.Count > 0 ? string.Join(" - ", types) : "";
    }
}
