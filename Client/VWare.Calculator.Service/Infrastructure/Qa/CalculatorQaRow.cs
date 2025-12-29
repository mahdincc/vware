namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Represents a single Calculator result row for QA export.
/// This is the standard internal result record used by both Live and QA sinks.
///
/// Column Mapping (SnappShopQA sheet):
/// - Column A: SnappShopID (key for matching)
/// - Column G: SupplierName
/// - Column H: SupplierPrice
/// - Column I: CrawledAt
/// - Column J: SnappshopFinalPrice
/// - Column K: WinBuyBox (0/1)
/// - Column L: WinAdi (0/1)
/// - Column M: WinSarfe (0/1)
/// - Column N: WinExpress (0/1)
/// - Column Q: SyncMethod
/// - Column R: PricingMethod
/// - Column S: ErrorFlag
/// </summary>
public class CalculatorQaRow
{
    // ===== Key for Row Matching (Column A) =====

    /// <summary>
    /// The SnappShopID used to match rows in the sheet.
    /// This is the sole key for matching - corresponds to Column A.
    /// </summary>
    public string SnappShopId { get; set; } = string.Empty;

    // ===== Output Columns (G-N, Q-S) =====

    /// <summary>
    /// The supplier name selected for pricing this item.
    /// Maps to: Column G
    /// </summary>
    public string? SupplierName { get; set; }

    /// <summary>
    /// The supplier price (BuyPrice) used for pricing.
    /// Maps to: Column H (as long integer, no decimals)
    /// </summary>
    public long SupplierPrice { get; set; }

    /// <summary>
    /// Timestamp when the selected offer was crawled.
    /// Maps to: Column I (ISO format or Persian datetime)
    /// </summary>
    public DateTime? CrawledAt { get; set; }

    /// <summary>
    /// The final selling price calculated by the Calculator.
    /// Maps to: Column J (as long integer, no decimals)
    /// </summary>
    public long FinalPrice { get; set; }

    /// <summary>
    /// Whether we win BuyBox overall (0 or 1).
    /// Maps to: Column K
    /// </summary>
    public int WinBuyBox { get; set; }

    /// <summary>
    /// Whether we win Adi delivery type (0 or 1).
    /// Maps to: Column L
    /// </summary>
    public int WinAdi { get; set; }

    /// <summary>
    /// Whether we win Sarfe/economical delivery type (0 or 1).
    /// Maps to: Column M
    /// </summary>
    public int WinSarfe { get; set; }

    /// <summary>
    /// Whether we win Express delivery type (0 or 1).
    /// Maps to: Column N
    /// </summary>
    public int WinExpress { get; set; }

    /// <summary>
    /// The sync/match method used (e.g., "UniqId", "Link+Color", "FloorPriceOnly").
    /// Maps to: Column Q
    /// </summary>
    public string SyncMethod { get; set; } = string.Empty;

    /// <summary>
    /// The pricing method used by engine (e.g., "BuyBox", "FloorPrice", "MaxMargin").
    /// Maps to: Column R
    /// </summary>
    public string PricingMethod { get; set; } = string.Empty;

    /// <summary>
    /// Error/warning flags concatenated with "|".
    /// Empty if no issues.
    /// Maps to: Column S
    /// </summary>
    public string ErrorFlag { get; set; } = string.Empty;

    // ===== Internal-Only Diagnostics (not written to sheet) =====

    /// <summary>
    /// The SnappShop product link.
    /// </summary>
    public string? Link { get; set; }

    /// <summary>
    /// The product number extracted from link.
    /// </summary>
    public long? ProductNumber { get; set; }

    /// <summary>
    /// The color requested from sheet.
    /// </summary>
    public string? Color { get; set; }

    /// <summary>
    /// The normalized variant key.
    /// </summary>
    public string? VariantKey { get; set; }

    /// <summary>
    /// The category ID.
    /// </summary>
    public string? CategoryId { get; set; }

    /// <summary>
    /// The category title.
    /// </summary>
    public string? CategoryTitle { get; set; }

    /// <summary>
    /// The BuyBox price (competitor price we're competing against).
    /// </summary>
    public long? BuyBoxPrice { get; set; }

    /// <summary>
    /// The floor price (minimum acceptable selling price).
    /// </summary>
    public long? FloorPrice { get; set; }

    /// <summary>
    /// Whether BuyPrice was detected from supplier offers.
    /// </summary>
    public bool BuyPriceDetected { get; set; }

    /// <summary>
    /// Number of supplier offers considered.
    /// </summary>
    public int OfferCountConsidered { get; set; }

    /// <summary>
    /// The match strategy used for SnappShop product lookup.
    /// </summary>
    public string? MatchStrategy { get; set; }

    /// <summary>
    /// Whether this row was successfully processed.
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// The skip reason if not successful.
    /// </summary>
    public string? SkipReason { get; set; }

    // ===== Helper Methods =====

    /// <summary>
    /// Formats CrawledAt as ISO datetime string.
    /// </summary>
    public string FormatCrawledAt()
    {
        if (!CrawledAt.HasValue)
            return string.Empty;
        return CrawledAt.Value.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>
    /// Creates a row for a skipped item.
    /// </summary>
    public static CalculatorQaRow CreateSkipped(string snappShopId, string skipReason, string errorFlag)
    {
        return new CalculatorQaRow
        {
            SnappShopId = snappShopId,
            IsSuccess = false,
            SkipReason = skipReason,
            ErrorFlag = errorFlag
        };
    }

    /// <summary>
    /// Creates a row for a successful item.
    /// </summary>
    public static CalculatorQaRow CreateSuccess(
        string snappShopId,
        string supplierName,
        long supplierPrice,
        DateTime? crawledAt,
        long finalPrice,
        int winBuyBox,
        int winAdi,
        int winSarfe,
        int winExpress,
        string syncMethod,
        string pricingMethod)
    {
        return new CalculatorQaRow
        {
            SnappShopId = snappShopId,
            SupplierName = supplierName,
            SupplierPrice = supplierPrice,
            CrawledAt = crawledAt,
            FinalPrice = finalPrice,
            WinBuyBox = winBuyBox,
            WinAdi = winAdi,
            WinSarfe = winSarfe,
            WinExpress = winExpress,
            SyncMethod = syncMethod,
            PricingMethod = pricingMethod,
            IsSuccess = true
        };
    }
}
