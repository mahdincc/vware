namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Represents a single Calculator pricing result for QA export.
/// Contains only the fields that should be written to the SnappShop - Data Model sheet.
/// </summary>
public class QaCalculatorResult
{
    /// <summary>
    /// The SnappshopID used to match rows in the sheet (sole key for matching).
    /// </summary>
    public string? SnappshopId { get; set; }

    // ===== VWare Output Columns =====

    /// <summary>
    /// The supplier name selected by the Calculator for this item.
    /// Maps to: SupplierName (VWare)
    /// </summary>
    public string? SupplierName { get; set; }

    /// <summary>
    /// The supplier price chosen by the Calculator (basis for final pricing).
    /// Maps to: SupplierPrice (VWare)
    /// </summary>
    public decimal? SupplierPrice { get; set; }

    /// <summary>
    /// Timestamp of the crawl record used for the selected supplier price.
    /// Maps to: LastCrawledAt (VWare)
    /// </summary>
    public DateTime? LastCrawledAt { get; set; }

    /// <summary>
    /// The final selling price calculated by the Calculator.
    /// Maps to: SnappshopFinalPrice (VWare)
    /// </summary>
    public long? SnappshopFinalPrice { get; set; }

    /// <summary>
    /// Whether we win BuyBox (0 or 1).
    /// Maps to: WinBuyBox (VWare)
    /// </summary>
    public int? WinBuyBox { get; set; }

    /// <summary>
    /// Whether we win Adi (0 or 1).
    /// Maps to: WinAdi (VWare)
    /// </summary>
    public int? WinAdi { get; set; }

    /// <summary>
    /// Whether we win bSarfe (0 or 1).
    /// Maps to: WinbSarfe (VWare)
    /// </summary>
    public int? WinbSarfe { get; set; }

    /// <summary>
    /// Whether we win Express (0 or 1).
    /// Maps to: WinExpress (VWare)
    /// </summary>
    public int? WinExpress { get; set; }

    /// <summary>
    /// Error/skip reason if Calculator fails or cannot compute a price.
    /// Maps to: ErrorFlag (VWare)
    /// </summary>
    public string? ErrorFlag { get; set; }

    // ===== Helper methods =====

    public static string FormatDateTime(DateTime? value)
    {
        if (!value.HasValue) return string.Empty;

        // Convert UTC to Tehran timezone (Iran Standard Time, UTC+3:30)
        var tehranTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
        var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
            tehranTimeZone);

        return tehranTime.ToString("yyyy-MM-dd HH:mm:ss");
    }

    public static string FormatPrice(decimal? value)
    {
        if (!value.HasValue) return string.Empty;
        return value.Value.ToString("N0");
    }

    public static string FormatPrice(long? value)
    {
        if (!value.HasValue) return string.Empty;
        return value.Value.ToString("N0");
    }
}
