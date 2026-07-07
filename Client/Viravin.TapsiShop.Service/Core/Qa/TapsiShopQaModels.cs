using System.Globalization;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Input data parsed from TapsiShopQA sheet row (columns A-V).
/// </summary>
public sealed class TapsiShopQaInputRow
{
    // Identity
    public int SheetRowIndex { get; set; }          // 0-based index from row 2
    public bool Enabled { get; set; }
    public string RowKey { get; set; } = string.Empty;

    // Profiles
    public string? PricingProfile { get; set; }
    public string? StockProfile { get; set; }
    public string? NotesUser { get; set; }

    // Product Identity
    public string? TapsiProductId { get; set; }
    public string TapsiSku { get; set; } = string.Empty;
    public string? Hsin { get; set; }
    public string? Title { get; set; }
    public string? Link { get; set; }
    public string? Status { get; set; }
    public string? Color { get; set; }
    public int? WarrantyMonths { get; set; }
    public string? VariantKey { get; set; }

    // Pricing Parameters
    public decimal? CommissionRate { get; set; }
    public long? DeliveryCostRial { get; set; }
    public string? MinMarginType { get; set; }      // "Percent" or "Rial"
    public decimal? MinMarginValue { get; set; }
    public long? PriceFloorRial { get; set; }
    public long? PriceCeilRial { get; set; }
    public bool ForceSpecialPrice { get; set; }
    public long? SpecialPriceDeltaRial { get; set; }

    /// <summary>
    /// Parses a sheet row into a TapsiShopQaInputRow.
    /// </summary>
    public static TapsiShopQaInputRow Parse(IList<object> row, int rowIndex)
    {
        var result = new TapsiShopQaInputRow
        {
            SheetRowIndex = rowIndex,
            Enabled = ParseBool(GetCell(row, TapsiShopQaSchema.ColEnabled)),
            RowKey = GetCell(row, TapsiShopQaSchema.ColRowKey) ?? string.Empty,
            PricingProfile = GetCell(row, TapsiShopQaSchema.ColPricingProfile),
            StockProfile = GetCell(row, TapsiShopQaSchema.ColStockProfile),
            NotesUser = GetCell(row, TapsiShopQaSchema.ColNotesUser),
            TapsiProductId = GetCell(row, TapsiShopQaSchema.ColTapsiProductId),
            TapsiSku = GetCell(row, TapsiShopQaSchema.ColTapsiSku) ?? string.Empty,
            Hsin = GetCell(row, TapsiShopQaSchema.ColHsin),
            Title = GetCell(row, TapsiShopQaSchema.ColTitle),
            Link = GetCell(row, TapsiShopQaSchema.ColLink),
            Status = GetCell(row, TapsiShopQaSchema.ColStatus),
            Color = GetCell(row, TapsiShopQaSchema.ColColor),
            WarrantyMonths = ParseInt(GetCell(row, TapsiShopQaSchema.ColWarrantyMonths)),
            VariantKey = GetCell(row, TapsiShopQaSchema.ColVariantKey),
            CommissionRate = ParseDecimal(GetCell(row, TapsiShopQaSchema.ColCommissionRate)),
            DeliveryCostRial = ParseLong(GetCell(row, TapsiShopQaSchema.ColDeliveryCostRial)),
            MinMarginType = GetCell(row, TapsiShopQaSchema.ColMinMarginType),
            MinMarginValue = ParseDecimal(GetCell(row, TapsiShopQaSchema.ColMinMarginValue)),
            PriceFloorRial = ParseLong(GetCell(row, TapsiShopQaSchema.ColPriceFloorRial)),
            PriceCeilRial = ParseLong(GetCell(row, TapsiShopQaSchema.ColPriceCeilRial)),
            ForceSpecialPrice = ParseBool(GetCell(row, TapsiShopQaSchema.ColForceSpecialPrice)),
            SpecialPriceDeltaRial = ParseLong(GetCell(row, TapsiShopQaSchema.ColSpecialPriceDeltaRial))
        };

        return result;
    }

    private static string? GetCell(IList<object> row, int index)
    {
        if (index >= row.Count) return null;
        var val = row[index]?.ToString()?.Trim();
        return string.IsNullOrEmpty(val) ? null : val;
    }

    private static bool ParseBool(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return false;
        return val.Equals("TRUE", StringComparison.OrdinalIgnoreCase) ||
               val.Equals("1", StringComparison.Ordinal) ||
               val.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    private static int? ParseInt(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return null;
        return int.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : null;
    }

    private static long? ParseLong(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return null;
        return long.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : null;
    }

    private static decimal? ParseDecimal(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return null;
        return decimal.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : null;
    }

    /// <summary>
    /// Validates the input row and returns any validation errors.
    /// </summary>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(RowKey))
        {
            errors.Add("RowKey is required");
        }

        if (string.IsNullOrWhiteSpace(TapsiSku) && string.IsNullOrWhiteSpace(TapsiProductId))
        {
            errors.Add("Either TapsiSKU or TapsiProductId is required");
        }

        if (CommissionRate.HasValue && (CommissionRate < 0 || CommissionRate > 100))
        {
            errors.Add("CommissionRate must be between 0 and 100");
        }

        if (MinMarginValue.HasValue && MinMarginValue < 0)
        {
            errors.Add("MinMarginValue must be non-negative");
        }

        if (PriceFloorRial.HasValue && PriceCeilRial.HasValue && PriceFloorRial > PriceCeilRial)
        {
            errors.Add("PriceFloorRial cannot exceed PriceCeilRial");
        }

        return errors;
    }
}

/// <summary>
/// Output data to write back to TapsiShopQA sheet row (columns W-AZ).
/// </summary>
public sealed class TapsiShopQaOutputRow
{
    // DB Mapping
    public string? DbProductKey { get; set; }

    // Supplier Data
    public string? SupplierName { get; set; }
    public string? SupplierUrl { get; set; }
    public long? BuyPriceRial { get; set; }
    public DateTime? BuyPriceAtUtc { get; set; }
    public double? CrawlAgeHours { get; set; }
    public string? CrawlerSource { get; set; }
    public decimal? SupplierScore { get; set; }
    public string DbFreshnessVerdict { get; set; } = "Unknown"; // Fresh/Stale/Unknown

    // Computed Prices
    public long? TargetBasePriceRial { get; set; }
    public long? TargetFinalPriceRial { get; set; }
    public long? TargetSpecialPriceRial { get; set; }
    public long? FeeRial { get; set; }
    public long? NetPaymentRial { get; set; }

    // Stock
    public int TargetStock { get; set; }

    // Margin
    public long? MarginRial { get; set; }
    public decimal? MarginPct { get; set; }

    // Processing Details
    public string? RoundingRule { get; set; }
    public string? ConstraintsApplied { get; set; }

    // Guard
    public string GuardVerdict { get; set; } = "Unknown"; // Allowed/Blocked
    public string? GuardReasonCodes { get; set; }

    // Action
    public string Action { get; set; } = "Skip"; // Update/Skip/Error

    // Status
    public string? ErrorFlag { get; set; }
    public string? NotesVWare { get; set; }

    // Run Context
    public string RunId { get; set; } = string.Empty;
    public string Mode { get; set; } = "TapsiShopQA";
    public DateTime ComputedAtUtc { get; set; }
    public string? ReferenceCode { get; set; }

    // Sink Status
    public string QaSinkStatus { get; set; } = "Pending"; // Written/Failed/Pending
    public string? QaSinkMessage { get; set; }

    /// <summary>
    /// Builds a list of cell values in output column order (W-AZ).
    /// </summary>
    public IList<object> ToSheetRow()
    {
        return new List<object>
        {
            DbProductKey ?? string.Empty,                                    // W
            SupplierName ?? string.Empty,                                    // X
            SupplierUrl ?? string.Empty,                                     // Y
            BuyPriceRial?.ToString() ?? string.Empty,                        // Z
            FormatUtcDateTime(BuyPriceAtUtc),                                // AA
            CrawlAgeHours?.ToString("F1", CultureInfo.InvariantCulture) ?? string.Empty, // AB
            CrawlerSource ?? string.Empty,                                   // AC
            SupplierScore?.ToString("F2", CultureInfo.InvariantCulture) ?? string.Empty, // AD
            DbFreshnessVerdict,                                              // AE
            TargetBasePriceRial?.ToString() ?? string.Empty,                 // AF
            TargetFinalPriceRial?.ToString() ?? string.Empty,                // AG
            TargetSpecialPriceRial?.ToString() ?? string.Empty,              // AH
            FeeRial?.ToString() ?? string.Empty,                             // AI
            NetPaymentRial?.ToString() ?? string.Empty,                      // AJ
            TargetStock.ToString(),                                          // AK
            MarginRial?.ToString() ?? string.Empty,                          // AL
            MarginPct?.ToString("F2", CultureInfo.InvariantCulture) ?? string.Empty, // AM
            RoundingRule ?? string.Empty,                                    // AN
            ConstraintsApplied ?? string.Empty,                              // AO
            GuardVerdict,                                                    // AP
            GuardReasonCodes ?? string.Empty,                                // AQ
            Action,                                                          // AR
            ErrorFlag ?? string.Empty,                                       // AS
            NotesVWare ?? string.Empty,                                      // AT
            RunId,                                                           // AU
            Mode,                                                            // AV
            FormatUtcDateTime(ComputedAtUtc),                                // AW
            ReferenceCode ?? string.Empty,                                   // AX
            QaSinkStatus,                                                    // AY
            QaSinkMessage ?? string.Empty                                    // AZ
        };
    }

    private static string FormatUtcDateTime(DateTime? dt)
    {
        return dt?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>
    /// Creates an output row for a skipped/disabled input.
    /// </summary>
    public static TapsiShopQaOutputRow CreateSkipped(string runId, string reason)
    {
        return new TapsiShopQaOutputRow
        {
            RunId = runId,
            Mode = "TapsiShopQA",
            ComputedAtUtc = DateTime.UtcNow,
            Action = "Skip",
            GuardVerdict = "Blocked",
            GuardReasonCodes = "DISABLED",
            NotesVWare = reason,
            TargetStock = 0
        };
    }

    /// <summary>
    /// Creates an output row for an error condition.
    /// </summary>
    public static TapsiShopQaOutputRow CreateError(string runId, string errorFlag, string notes)
    {
        return new TapsiShopQaOutputRow
        {
            RunId = runId,
            Mode = "TapsiShopQA",
            ComputedAtUtc = DateTime.UtcNow,
            Action = "Error",
            GuardVerdict = "Blocked",
            ErrorFlag = errorFlag,
            NotesVWare = notes,
            TargetStock = 0
        };
    }
}

/// <summary>
/// Combined row for processing (input + output).
/// </summary>
public sealed class TapsiShopQaProcessedRow
{
    public TapsiShopQaInputRow Input { get; init; } = null!;
    public TapsiShopQaOutputRow Output { get; init; } = null!;
}

/// <summary>
/// Run summary for TapsiShopQA mode.
/// </summary>
public sealed class TapsiShopQaRunSummary
{
    public string RunId { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime CompletedAtUtc { get; set; }
    public TimeSpan Duration => CompletedAtUtc - StartedAtUtc;

    // Counters
    public int TotalRows { get; set; }
    public int EnabledRows { get; set; }
    public int ProcessedRows { get; set; }
    public int AllowedRows { get; set; }
    public int BlockedRows { get; set; }
    public int ErroredRows { get; set; }

    // Write stats
    public int RowsWritten { get; set; }
    public int RowsFailedWrite { get; set; }

    // Error breakdown
    public Dictionary<string, int> ErrorFlagCounts { get; } = new(StringComparer.OrdinalIgnoreCase);

    // Guard reason breakdown
    public Dictionary<string, int> GuardReasonCounts { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void IncrementErrorFlag(string? errorFlag)
    {
        if (string.IsNullOrWhiteSpace(errorFlag)) return;
        foreach (var flag in errorFlag.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = flag.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;
            ErrorFlagCounts.TryGetValue(trimmed, out var count);
            ErrorFlagCounts[trimmed] = count + 1;
        }
    }

    public void IncrementGuardReason(string? reasonCodes)
    {
        if (string.IsNullOrWhiteSpace(reasonCodes)) return;
        foreach (var code in reasonCodes.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = code.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;
            GuardReasonCounts.TryGetValue(trimmed, out var count);
            GuardReasonCounts[trimmed] = count + 1;
        }
    }
}
