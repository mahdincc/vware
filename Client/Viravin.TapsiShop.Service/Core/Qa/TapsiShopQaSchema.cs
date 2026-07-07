namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Defines the exact schema for TapsiShopQA Google Sheet (V2).
///
/// Target Sheet: https://docs.google.com/spreadsheets/d/1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0
/// Tab: TapsiShopQA
///
/// Columns A-V are INPUTS (user-managed).
/// Columns W-AZ are OUTPUTS (VWare-managed, overwritten each run).
/// </summary>
public static class TapsiShopQaSchema
{
    // ===== SCHEMA VERSION =====
    public const string SchemaVersion = "2.0";
    public const int TotalColumnCount = 52; // A-AZ

    // ===== INPUT COLUMNS (A-V, indices 0-21) =====
    public const int ColEnabled = 0;              // A: TRUE/FALSE
    public const int ColRowKey = 1;               // B: Unique row identifier
    public const int ColPricingProfile = 2;       // C: Pricing profile name
    public const int ColStockProfile = 3;         // D: Stock profile name
    public const int ColNotesUser = 4;            // E: User notes
    public const int ColTapsiProductId = 5;       // F: Tapsi product ID
    public const int ColTapsiSku = 6;             // G: Tapsi SKU
    public const int ColHsin = 7;                 // H: HSIN
    public const int ColTitle = 8;                // I: Product title
    public const int ColLink = 9;                 // J: Link
    public const int ColStatus = 10;              // K: Status
    public const int ColColor = 11;               // L: Color
    public const int ColWarrantyMonths = 12;      // M: Warranty in months
    public const int ColVariantKey = 13;          // N: Variant key
    public const int ColCommissionRate = 14;      // O: Commission rate %
    public const int ColDeliveryCostRial = 15;    // P: Delivery cost in Rial
    public const int ColMinMarginType = 16;       // Q: Min margin type (Percent/Rial)
    public const int ColMinMarginValue = 17;      // R: Min margin value
    public const int ColPriceFloorRial = 18;      // S: Price floor in Rial
    public const int ColPriceCeilRial = 19;       // T: Price ceiling in Rial
    public const int ColForceSpecialPrice = 20;   // U: Force special price (TRUE/FALSE)
    public const int ColSpecialPriceDeltaRial = 21; // V: Special price delta in Rial

    public const int InputColumnCount = 22;       // A-V = 22 columns
    public const int FirstInputColumn = 0;        // A
    public const int LastInputColumn = 21;        // V

    // ===== OUTPUT COLUMNS (W-AZ, indices 22-51) =====
    public const int ColDbProductKey = 22;        // W: DB product key (mapping result)
    public const int ColSupplierName = 23;        // X: Selected supplier name
    public const int ColSupplierUrl = 24;         // Y: Supplier URL
    public const int ColBuyPriceRial = 25;        // Z: Buy price in Rial
    public const int ColBuyPriceAtUtc = 26;       // AA: Buy price timestamp (UTC)
    public const int ColCrawlAgeHours = 27;       // AB: Crawl age in hours
    public const int ColCrawlerSource = 28;       // AC: Crawler source
    public const int ColSupplierScore = 29;       // AD: Supplier score
    public const int ColDbFreshnessVerdict = 30;  // AE: DB freshness verdict (Fresh/Stale/Unknown)
    public const int ColTargetBasePriceRial = 31; // AF: Target base price in Rial
    public const int ColTargetFinalPriceRial = 32; // AG: Target final price in Rial
    public const int ColTargetSpecialPriceRial = 33; // AH: Target special price in Rial
    public const int ColFeeRial = 34;             // AI: Fee in Rial
    public const int ColNetPaymentRial = 35;      // AJ: Net payment in Rial
    public const int ColTargetStock = 36;         // AK: Target stock quantity
    public const int ColMarginRial = 37;          // AL: Margin in Rial
    public const int ColMarginPct = 38;           // AM: Margin percent
    public const int ColRoundingRule = 39;        // AN: Rounding rule applied
    public const int ColConstraintsApplied = 40;  // AO: Constraints applied
    public const int ColGuardVerdict = 41;        // AP: Guard verdict (Allowed/Blocked)
    public const int ColGuardReasonCodes = 42;    // AQ: Guard reason codes
    public const int ColAction = 43;              // AR: Action (Update/Skip/Error)
    public const int ColErrorFlag = 44;           // AS: Error flag
    public const int ColNotesVWare = 45;          // AT: VWare notes
    public const int ColRunId = 46;               // AU: Run ID
    public const int ColMode = 47;                // AV: Mode (TapsiShopQA)
    public const int ColComputedAtUtc = 48;       // AW: Computed timestamp (UTC)
    public const int ColReferenceCode = 49;       // AX: Reference code
    public const int ColQaSinkStatus = 50;        // AY: QA sink status (Written/Failed)
    public const int ColQaSinkMessage = 51;       // AZ: QA sink message

    public const int OutputColumnCount = 30;      // W-AZ = 30 columns
    public const int FirstOutputColumn = 22;      // W
    public const int LastOutputColumn = 51;       // AZ

    // ===== HEADER ROW =====
    /// <summary>
    /// Returns the exact header row for the TapsiShopQA schema.
    /// Must be written to row 1 exactly as specified.
    /// </summary>
    public static IList<object> GetHeaderRow()
    {
        return new List<object>
        {
            // INPUTS (A-V)
            "Enabled",               // A
            "RowKey",                // B
            "PricingProfile",        // C
            "StockProfile",          // D
            "Notes(User)",           // E
            "TapsiProductId",        // F
            "TapsiSKU",              // G
            "HSIN",                  // H
            "Title",                 // I
            "Link",                  // J
            "Status",                // K
            "Color",                 // L
            "WarrantyMonths",        // M
            "VariantKey",            // N
            "CommissionRate",        // O
            "DeliveryCostRial",      // P
            "MinMarginType",         // Q
            "MinMarginValue",        // R
            "PriceFloorRial",        // S
            "PriceCeilRial",         // T
            "ForceSpecialPrice",     // U
            "SpecialPriceDeltaRial", // V
            // OUTPUTS (W-AZ)
            "DbProductKey",          // W
            "SupplierName",          // X
            "SupplierUrl",           // Y
            "BuyPriceRial",          // Z
            "BuyPriceAtUtc",         // AA
            "CrawlAgeHours",         // AB
            "CrawlerSource",         // AC
            "SupplierScore",         // AD
            "DbFreshnessVerdict",    // AE
            "TargetBasePriceRial",   // AF
            "TargetFinalPriceRial",  // AG
            "TargetSpecialPriceRial",// AH
            "FeeRial",               // AI
            "NetPaymentRial",        // AJ
            "TargetStock",           // AK
            "MarginRial",            // AL
            "MarginPct",             // AM
            "RoundingRule",          // AN
            "ConstraintsApplied",    // AO
            "GuardVerdict",          // AP
            "GuardReasonCodes",      // AQ
            "Action",                // AR
            "ErrorFlag",             // AS
            "Notes(VWare)",          // AT
            "RunId",                 // AU
            "Mode",                  // AV
            "ComputedAtUtc",         // AW
            "ReferenceCode",         // AX
            "QaSinkStatus",          // AY
            "QaSinkMessage"          // AZ
        };
    }

    /// <summary>
    /// Gets the A1 notation for the header row.
    /// </summary>
    public static string GetHeaderRange(string sheetName)
    {
        return $"'{sheetName}'!A1:AZ1";
    }

    /// <summary>
    /// Gets the A1 notation for reading all data rows (inputs only).
    /// </summary>
    public static string GetInputDataRange(string sheetName)
    {
        return $"'{sheetName}'!A2:V";
    }

    /// <summary>
    /// Gets the A1 notation for updating output columns for a specific row.
    /// </summary>
    public static string GetOutputRangeForRow(string sheetName, int rowIndex)
    {
        // rowIndex is 0-based from data (row 2 in sheet = index 0)
        int sheetRow = rowIndex + 2;
        return $"'{sheetName}'!W{sheetRow}:AZ{sheetRow}";
    }

    /// <summary>
    /// Gets the A1 notation for the full data range (all columns).
    /// </summary>
    public static string GetFullDataRange(string sheetName)
    {
        return $"'{sheetName}'!A2:AZ";
    }

    /// <summary>
    /// Converts a column index (0-based) to A1 notation letter.
    /// </summary>
    public static string ColumnIndexToLetter(int index)
    {
        if (index < 26)
        {
            return ((char)('A' + index)).ToString();
        }
        else
        {
            int first = (index / 26) - 1;
            int second = index % 26;
            return ((char)('A' + first)).ToString() + ((char)('A' + second)).ToString();
        }
    }
}
