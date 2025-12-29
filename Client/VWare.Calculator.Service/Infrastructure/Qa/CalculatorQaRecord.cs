namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Represents a row in the SnappShop - Data Model Google Sheet.
/// Maps to the VWare columns that need to be populated by Calculator QA.
/// </summary>
public class CalculatorQaRecord
{
    // Row identifier (matches SnappshopID in sheet)
    public string? SnappshopId { get; set; }
    public string? SnappshopLink { get; set; }
    public string? ColorSnappshop { get; set; }

    // VWare columns to update
    public string? ErrorFlag { get; set; }
    public DateTime? LastCrawledAt { get; set; }
    public DateTime? LastPriceUpdate { get; set; }
    public DateTime? LastSync { get; set; }

    // Pricing
    public decimal? SnappshopBasePrice { get; set; }
    public decimal? SnappshopFinalPrice { get; set; }
    public int? SnappshopDiscountPercent { get; set; }
    public string? PricingMethodVWare { get; set; }

    // Product attributes
    public string? SnappshopFeaturePackJson { get; set; }
    public string? SnappshopAttributesRawJson { get; set; }
    public decimal? SnappshopRating { get; set; }
    public int? SnappshopReviewsCount { get; set; }
    public string? SnappshopStockStatus { get; set; }

    // Supplier data (from SupplierOfferPrices)
    public string? SupplierName { get; set; }
    public decimal? SupplierPrice { get; set; }

    // Win columns
    public string? WinBuyBox { get; set; }  // Y/N/NA
    public string? WinAdi { get; set; }      // Y/N/NA
    public string? WinbSarfe { get; set; }   // Y/N/NA
    public string? WinExpress { get; set; }  // Y/N/NA

    // Additional metadata (not in sheet but useful for processing)
    public string? NormalizedVariantKey { get; set; }
    public int? CompetitorCount { get; set; }
    public decimal? BuyBoxPrice { get; set; }
    public string? BuyBoxSellerName { get; set; }

    /// <summary>
    /// Converts a bool? to Y/N/NA string for Google Sheets.
    /// </summary>
    public static string? FormatWinColumn(bool? value)
    {
        if (!value.HasValue) return "NA";
        return value.Value ? "Y" : "N";
    }

    /// <summary>
    /// Converts a datetime to a formatted string for Google Sheets.
    /// </summary>
    public static string? FormatDateTime(DateTime? value)
    {
        if (!value.HasValue) return null;
        return value.Value.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>
    /// Converts a decimal to a formatted price string.
    /// </summary>
    public static string? FormatPrice(decimal? value)
    {
        if (!value.HasValue) return null;
        return value.Value.ToString("N0");
    }

    /// <summary>
    /// Creates a QA record from a SnappShopOfferSnapshot.
    /// </summary>
    public static CalculatorQaRecord FromSnapshot(
        Domains.SnappShopOfferSnapshot snapshot,
        string? supplierName = null,
        decimal? supplierPrice = null)
    {
        return new CalculatorQaRecord
        {
            SnappshopId = snapshot.SnappShopProductId,
            SnappshopLink = snapshot.ProductUrl,
            ColorSnappshop = snapshot.ColorNormalized ?? snapshot.ColorRaw,

            ErrorFlag = snapshot.SkipReason,
            LastCrawledAt = snapshot.CapturedAtUtc,
            LastPriceUpdate = snapshot.UpdateApplied ? DateTime.UtcNow : null,
            LastSync = DateTime.UtcNow,

            SnappshopBasePrice = snapshot.Price,
            SnappshopFinalPrice = snapshot.SpecialPrice ?? snapshot.Price,
            SnappshopDiscountPercent = snapshot.SpecialPricePercentDiscount,
            PricingMethodVWare = snapshot.PricingMethodUsed,

            SnappshopFeaturePackJson = snapshot.FeaturePackJson,
            SnappshopAttributesRawJson = snapshot.AttributesJson,
            SnappshopRating = snapshot.ProductRating,
            SnappshopReviewsCount = snapshot.ProductReviewCount,
            SnappshopStockStatus = GetStockStatus(snapshot),

            SupplierName = supplierName ?? snapshot.BestSupplierName,
            SupplierPrice = supplierPrice ?? snapshot.BestSupplierPrice,

            WinBuyBox = FormatWinColumn(snapshot.WinBuyBox),
            WinAdi = FormatWinColumn(snapshot.WinAdi),
            WinbSarfe = FormatWinColumn(snapshot.WinbSarfe),
            WinExpress = FormatWinColumn(snapshot.WinExpress),

            NormalizedVariantKey = snapshot.NormalizedVariantKey,
            CompetitorCount = snapshot.CompetitorCount,
            BuyBoxPrice = snapshot.BuyBoxPrice,
            BuyBoxSellerName = snapshot.BuyBoxSellerName
        };
    }

    private static string GetStockStatus(Domains.SnappShopOfferSnapshot snapshot)
    {
        if (snapshot.Stock > 0)
            return $"InStock ({snapshot.Stock})";
        if (snapshot.IsAvailableInVendorInventory == true)
            return "InStock (Vendor)";
        if (snapshot.IsAvailableInShop == true)
            return "InStock";
        return "OutOfStock";
    }

    /// <summary>
    /// Converts to a list of values for Google Sheets update.
    /// Order must match the column order in the sheet.
    /// </summary>
    public IList<object?> ToRowValues()
    {
        // Returns values in the order they appear in the Google Sheet
        // This must be updated if the sheet structure changes
        return new List<object?>
        {
            ErrorFlag,
            FormatDateTime(LastCrawledAt),
            FormatDateTime(LastPriceUpdate),
            FormatDateTime(LastSync),
            PricingMethodVWare,
            SnappshopAttributesRawJson,
            FormatPrice(SnappshopBasePrice),
            SnappshopDiscountPercent?.ToString(),
            SnappshopFeaturePackJson,
            FormatPrice(SnappshopFinalPrice),
            SnappshopRating?.ToString("F1"),
            SnappshopReviewsCount?.ToString(),
            SnappshopStockStatus,
            SupplierName,
            FormatPrice(SupplierPrice),
            WinAdi,
            WinbSarfe,
            WinBuyBox,
            WinExpress
        };
    }
}
