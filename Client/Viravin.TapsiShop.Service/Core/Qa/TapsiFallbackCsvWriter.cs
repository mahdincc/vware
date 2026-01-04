using System.Globalization;
using System.Text;
using Serilog;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Fallback CSV writer for TapsiShop QA rows when Google Sheets is unavailable.
/// Used in LIVE mode to prevent data loss when the primary sink fails.
/// </summary>
public sealed class TapsiFallbackCsvWriter
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<TapsiFallbackCsvWriter>();

    /// <summary>
    /// Default directory for fallback CSV files.
    /// </summary>
    public const string DefaultDirectory = "Cache/QA-Fallback";

    /// <summary>
    /// Writes QA rows to a fallback CSV file.
    /// </summary>
    /// <param name="rows">The QA rows to write.</param>
    /// <param name="runId">The run identifier (used in filename).</param>
    /// <param name="directory">The directory to write to. Defaults to Cache/QA-Fallback.</param>
    /// <returns>The path to the written CSV file, or null if write failed.</returns>
    public static string? WriteFallbackCsv(
        IReadOnlyList<TapsiQaRow> rows,
        string runId,
        string? directory = null)
    {
        if (rows.Count == 0)
        {
            _logger.Debug("TapsiFallbackCsvWriter: No rows to write");
            return null;
        }

        var dir = directory ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DefaultDirectory);

        try
        {
            // Ensure directory exists
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                _logger.Debug("TapsiFallbackCsvWriter: Created directory {Directory}", dir);
            }

            // Generate timestamped filename
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var fileName = $"TapsiShopQA-{timestamp}-{runId[..Math.Min(8, runId.Length)]}.csv";
            var filePath = Path.Combine(dir, fileName);

            // Write CSV with BOM for Excel compatibility
            using var writer = new StreamWriter(filePath, false, new UTF8Encoding(true));

            // Write header
            writer.WriteLine(GetCsvHeader());

            // Write rows
            foreach (var row in rows)
            {
                writer.WriteLine(ToCsvLine(row));
            }

            _logger.Information(
                "TapsiFallbackCsvWriter: Wrote {RowCount} rows to fallback CSV at {FilePath}",
                rows.Count,
                filePath);

            return filePath;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "TapsiFallbackCsvWriter: Failed to write fallback CSV to {Directory}", dir);
            return null;
        }
    }

    /// <summary>
    /// Gets the CSV header row matching the Google Sheets column order (A-Z).
    /// </summary>
    private static string GetCsvHeader()
    {
        return string.Join(",", new[]
        {
            "RunId",              // A
            "TimestampUtc",       // B
            "TimestampLocal",     // C
            "SKU",                // D
            "HSIN",               // E
            "SupplierName",       // F
            "SupplierPriceToman", // G
            "SupplierPriceRial",  // H
            "CrawledAt",          // I
            "TargetOriginalPrice",// J
            "TargetSpecialPrice", // K
            "TargetStock",        // L
            "GuardVerdict",       // M
            "GuardReason",        // N
            "DiffDetected",       // O
            "RemoteOriginalPrice",// P
            "RemoteSpecialPrice", // Q
            "RemoteStock",        // R
            "ReferenceCode",      // S
            "ApiResult",          // T
            "ApiMessage",         // U
            "RetryCount",         // V
            "TokenRefreshed",     // W
            "CategoryKey",        // X
            "AchievedMarginPercent", // Y
            "ErrorFlag"           // Z
        });
    }

    /// <summary>
    /// Converts a TapsiQaRow to a CSV line matching the Google Sheets column order.
    /// </summary>
    private static string ToCsvLine(TapsiQaRow row)
    {
        var values = new[]
        {
            Escape(row.RunId),                                              // A: RunId
            Escape(row.FormatTimestampUtc()),                               // B: TimestampUtc
            Escape(row.FormatTimestampLocal()),                             // C: TimestampLocal
            Escape(row.Sku),                                                // D: SKU
            Escape(row.Hsin ?? string.Empty),                               // E: HSIN
            Escape(row.SupplierName ?? string.Empty),                       // F: SupplierName
            row.SupplierPriceToman?.ToString("F0", CultureInfo.InvariantCulture) ?? string.Empty, // G: SupplierPriceToman
            row.SupplierPriceRial > 0 ? row.SupplierPriceRial.ToString("F0", CultureInfo.InvariantCulture) : string.Empty, // H: SupplierPriceRial
            Escape(row.FormatCrawledAt()),                                  // I: CrawledAt
            row.TargetOriginalPriceRial > 0 ? row.TargetOriginalPriceRial.ToString() : string.Empty, // J: TargetOriginalPrice
            row.TargetSpecialPriceRial > 0 ? row.TargetSpecialPriceRial.ToString() : string.Empty,   // K: TargetSpecialPrice
            row.TargetStock.ToString(),                                     // L: TargetStock
            Escape(row.GuardVerdict),                                       // M: GuardVerdict
            Escape(row.GuardReason ?? string.Empty),                        // N: GuardReason
            row.DiffDetected.ToString(),                                    // O: DiffDetected
            row.RemoteOriginalPriceRial?.ToString("F0", CultureInfo.InvariantCulture) ?? string.Empty, // P: RemoteOriginalPrice
            row.RemoteSpecialPriceRial?.ToString("F0", CultureInfo.InvariantCulture) ?? string.Empty,  // Q: RemoteSpecialPrice
            row.RemoteStock?.ToString() ?? string.Empty,                    // R: RemoteStock
            Escape(row.ReferenceCode ?? string.Empty),                      // S: ReferenceCode
            Escape(row.ApiResult),                                          // T: ApiResult
            Escape(row.ApiMessage ?? string.Empty),                         // U: ApiMessage
            row.RetryCount.ToString(),                                      // V: RetryCount
            row.TokenRefreshed.ToString(),                                  // W: TokenRefreshed
            Escape(row.CategoryKey ?? string.Empty),                        // X: CategoryKey
            row.AchievedMarginPercent?.ToString("F2", CultureInfo.InvariantCulture) ?? string.Empty, // Y: AchievedMarginPercent
            Escape(row.ErrorFlag)                                           // Z: ErrorFlag
        };

        return string.Join(",", values);
    }

    /// <summary>
    /// Escapes a value for CSV (handles commas, quotes, newlines).
    /// </summary>
    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // If value contains comma, quote, or newline, wrap in quotes and double any quotes
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
