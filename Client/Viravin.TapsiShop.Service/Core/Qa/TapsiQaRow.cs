namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Represents a single TapsiShop QA result row for export to Google Sheets.
/// Schema aligned with SnappShopQA pattern from VWare.Calculator.Service.
///
/// Target Sheet: https://docs.google.com/spreadsheets/d/1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0/edit?gid=1659926833
/// Sheet Tab: TapsiShopQA
///
/// Column Mapping (append-only):
/// - Column A: RunId
/// - Column B: Timestamp (UTC)
/// - Column C: TimestampLocal (Tehran)
/// - Column D: SKU (TapsiShop marketplace SKU)
/// - Column E: HSIN
/// - Column F: SupplierName
/// - Column G: SupplierPriceToman
/// - Column H: SupplierPriceRial
/// - Column I: CrawledAt
/// - Column J: TargetOriginalPrice (Rial)
/// - Column K: TargetSpecialPrice (Rial)
/// - Column L: TargetStock
/// - Column M: GuardVerdict (Allowed/Blocked)
/// - Column N: GuardReason
/// - Column O: DiffDetected (0/1)
/// - Column P: RemoteOriginalPrice (Rial)
/// - Column Q: RemoteSpecialPrice (Rial)
/// - Column R: RemoteStock
/// - Column S: ReferenceCode
/// - Column T: ApiResult (Success/Failed/DryRun/Skipped)
/// - Column U: ApiMessage
/// - Column V: RetryCount
/// - Column W: TokenRefreshed (0/1)
/// - Column X: CategoryKey
/// - Column Y: AchievedMarginPercent
/// - Column Z: ErrorFlag
/// </summary>
public sealed class TapsiQaRow
{
    // ===== Run Context =====

    /// <summary>
    /// The unique run identifier.
    /// </summary>
    public string RunId { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp in UTC.
    /// </summary>
    public DateTimeOffset TimestampUtc { get; set; }

    /// <summary>
    /// Timestamp in local Tehran time.
    /// </summary>
    public DateTimeOffset TimestampLocal { get; set; }

    // ===== Product Identity =====

    /// <summary>
    /// The TapsiShop marketplace SKU.
    /// </summary>
    public string Sku { get; set; } = string.Empty;

    /// <summary>
    /// The HSIN (TapsiShop product identifier).
    /// </summary>
    public string? Hsin { get; set; }

    // ===== Supplier Data =====

    /// <summary>
    /// The selected supplier name.
    /// </summary>
    public string? SupplierName { get; set; }

    /// <summary>
    /// The supplier purchase price in Toman.
    /// </summary>
    public decimal? SupplierPriceToman { get; set; }

    /// <summary>
    /// The supplier purchase price in Rial (source timestamp).
    /// </summary>
    public decimal SupplierPriceRial { get; set; }

    /// <summary>
    /// When the supplier price was crawled.
    /// </summary>
    public DateTime? CrawledAt { get; set; }

    // ===== Target Prices =====

    /// <summary>
    /// The computed target original price (Rial).
    /// </summary>
    public long TargetOriginalPriceRial { get; set; }

    /// <summary>
    /// The computed target special/final price (Rial).
    /// </summary>
    public long TargetSpecialPriceRial { get; set; }

    /// <summary>
    /// The target stock quantity.
    /// </summary>
    public int TargetStock { get; set; }

    // ===== Guard Decision =====

    /// <summary>
    /// Guard verdict: "Allowed" or "Blocked".
    /// </summary>
    public string GuardVerdict { get; set; } = "Allowed";

    /// <summary>
    /// Reason codes for guard decision.
    /// </summary>
    public string? GuardReason { get; set; }

    // ===== Diff Detection =====

    /// <summary>
    /// Whether a difference was detected (1) or not (0).
    /// </summary>
    public int DiffDetected { get; set; }

    /// <summary>
    /// Remote original price before update (Rial).
    /// </summary>
    public decimal? RemoteOriginalPriceRial { get; set; }

    /// <summary>
    /// Remote special price before update (Rial).
    /// </summary>
    public decimal? RemoteSpecialPriceRial { get; set; }

    /// <summary>
    /// Remote stock before update.
    /// </summary>
    public int? RemoteStock { get; set; }

    // ===== API Request/Response =====

    /// <summary>
    /// The idempotent reference code for the API request.
    /// </summary>
    public string? ReferenceCode { get; set; }

    /// <summary>
    /// API result: Success, Failed, DryRun, Skipped.
    /// </summary>
    public string ApiResult { get; set; } = string.Empty;

    /// <summary>
    /// API response message or error.
    /// </summary>
    public string? ApiMessage { get; set; }

    /// <summary>
    /// Number of retry attempts.
    /// </summary>
    public int RetryCount { get; set; }

    /// <summary>
    /// Whether token was refreshed during request (0/1).
    /// </summary>
    public int TokenRefreshed { get; set; }

    // ===== Pricing Details =====

    /// <summary>
    /// The category key used for pricing.
    /// </summary>
    public string? CategoryKey { get; set; }

    /// <summary>
    /// The achieved margin percent.
    /// </summary>
    public decimal? AchievedMarginPercent { get; set; }

    // ===== Error/Status =====

    /// <summary>
    /// Error/warning flags concatenated with "|".
    /// </summary>
    public string ErrorFlag { get; set; } = string.Empty;

    // ===== Internal Diagnostics (not written to sheet) =====

    /// <summary>
    /// Whether this row was successfully processed.
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// Skip reason if not successful.
    /// </summary>
    public string? SkipReason { get; set; }

    // ===== Helper Methods =====

    /// <summary>
    /// Formats CrawledAt as ISO datetime string.
    /// </summary>
    public string FormatCrawledAt()
    {
        return CrawledAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty;
    }

    /// <summary>
    /// Formats TimestampUtc as ISO datetime string.
    /// </summary>
    public string FormatTimestampUtc()
    {
        return TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>
    /// Formats TimestampLocal as Persian datetime string.
    /// </summary>
    public string FormatTimestampLocal()
    {
        return TimestampLocal.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>
    /// Creates a row for a skipped item.
    /// </summary>
    public static TapsiQaRow CreateSkipped(
        string runId,
        string sku,
        string? hsin,
        string skipReason,
        string errorFlag)
    {
        var now = DateTimeOffset.UtcNow;
        return new TapsiQaRow
        {
            RunId = runId,
            TimestampUtc = now,
            TimestampLocal = ToTehranTime(now),
            Sku = sku,
            Hsin = hsin,
            IsSuccess = false,
            SkipReason = skipReason,
            ErrorFlag = errorFlag,
            ApiResult = "Skipped",
            GuardVerdict = "Blocked",
            GuardReason = skipReason
        };
    }

    /// <summary>
    /// Creates a row for a successful computation.
    /// </summary>
    public static TapsiQaRow CreateSuccess(
        string runId,
        string sku,
        string? hsin,
        string? supplierName,
        decimal? supplierPriceToman,
        decimal supplierPriceRial,
        DateTime? crawledAt,
        long targetOriginalPrice,
        long targetSpecialPrice,
        int targetStock,
        string? categoryKey,
        decimal? achievedMargin,
        string? referenceCode)
    {
        var now = DateTimeOffset.UtcNow;
        return new TapsiQaRow
        {
            RunId = runId,
            TimestampUtc = now,
            TimestampLocal = ToTehranTime(now),
            Sku = sku,
            Hsin = hsin,
            SupplierName = supplierName,
            SupplierPriceToman = supplierPriceToman,
            SupplierPriceRial = supplierPriceRial,
            CrawledAt = crawledAt,
            TargetOriginalPriceRial = targetOriginalPrice,
            TargetSpecialPriceRial = targetSpecialPrice,
            TargetStock = targetStock,
            CategoryKey = categoryKey,
            AchievedMarginPercent = achievedMargin,
            ReferenceCode = referenceCode,
            IsSuccess = true,
            GuardVerdict = "Allowed"
        };
    }

    private static DateTimeOffset ToTehranTime(DateTimeOffset utc)
    {
        try
        {
            var tehranZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
            return TimeZoneInfo.ConvertTime(utc, tehranZone);
        }
        catch
        {
            // Fallback: UTC+3:30
            return utc.ToOffset(TimeSpan.FromHours(3.5));
        }
    }
}
