using System.Text;
using Calculator;
using Domains.Models.Calculator;
using Microsoft.Extensions.Options;
using Serilog;

namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Service for building Calculator QA results using the same data sources
/// and logic as the real Calculator pipeline.
///
/// Data flow:
/// 1. Read rows from "Robot - Data Model" sheet (same source as real Calculator)
/// 2. For each row, call Price.GetPriceListFromCrawlerDBAsync() to get supplier prices
/// 3. Calculate final price using the same Engine logic
/// 4. Map by SnappshopID for export to "SnappShop - Data Model" sheet
/// </summary>
public class CalculatorQaService
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<CalculatorQaService>();
    private readonly Price _price;
    private readonly GoogleSheet _googleSheet;
    private readonly SettingsModel _settings;

    public CalculatorQaService(
        Price price,
        GoogleSheet googleSheet,
        IOptionsMonitor<SettingsModel> settingsMonitor)
    {
        _price = price ?? throw new ArgumentNullException(nameof(price));
        _googleSheet = googleSheet ?? throw new ArgumentNullException(nameof(googleSheet));
        _settings = settingsMonitor?.CurrentValue ?? throw new ArgumentNullException(nameof(settingsMonitor));
    }

    /// <summary>
    /// Builds QA results using the same data flow as the real Calculator.
    /// Reads from "Robot - Data Model" sheet and processes each row.
    /// </summary>
    public async Task<List<QaCalculatorResult>> BuildQaResultsAsync()
    {
        _logger.Warning("CalculatorQaService: Building QA results from Robot - Data Model sheet...");

        var results = new List<QaCalculatorResult>();

        try
        {
            // Step 1: Read source data from Robot - Data Model sheet (same as real Calculator)
            var sheetName = _settings.GoogleSheet.Name;
            var spreadId = _settings.GoogleSheet.SpreadId;
            var columnRange = _settings.GoogleSheet.ColumnRange;

            _logger.Warning("CalculatorQaService: Reading from sheet '{SheetName}' (SpreadId: {SpreadId})",
                sheetName, spreadId);

            var sheetData = await _googleSheet.GetGoogleSheetDataAsync(sheetName, columnRange, spreadId);

            // Fallback to CSV if Google Sheets returned no data and CSV is configured
            if ((sheetData == null || sheetData.Count == 0) &&
                !string.IsNullOrWhiteSpace(_settings.GoogleSheet.CsvPath) &&
                File.Exists(_settings.GoogleSheet.CsvPath))
            {
                _logger.Warning("CalculatorQaService: Google Sheet returned no data, falling back to CSV at {Path}",
                    _settings.GoogleSheet.CsvPath);
                sheetData = LoadValuesFromCsv(_settings.GoogleSheet.CsvPath);
            }

            if (sheetData == null || sheetData.Count == 0)
            {
                _logger.Warning("CalculatorQaService: No data from sheet or CSV. Skipping QA run.");
                return results;
            }

            _logger.Warning("CalculatorQaService: Read {Count} rows from sheet", sheetData.Count);

            // Get column indices
            var snappShopIdIndex = _settings.GoogleSheet.ColumnIndex.SnappShopId;
            var statusIndex = _settings.GoogleSheet.ColumnIndex.Status;
            var snappShopLinkIndex = _settings.GoogleSheet.ColumnIndex.SnappShopLink;
            var snappShopColorIndex = _settings.GoogleSheet.ColumnIndex.SnappShopColor;

            // Filter rows (same logic as real Calculator)
            var filteredRows = sheetData
                .Where(row =>
                    row.Count > Math.Max(snappShopIdIndex, statusIndex) &&
                    !string.IsNullOrWhiteSpace(row.ElementAtOrDefault(snappShopIdIndex)?.ToString()) &&
                    !row[snappShopIdIndex]!.ToString()!.ToLowerInvariant().Contains("#n/a") &&
                    !string.IsNullOrWhiteSpace(row.ElementAtOrDefault(snappShopLinkIndex)?.ToString()))
                .ToList();

            _logger.Warning("CalculatorQaService: {Count} rows after filtering", filteredRows.Count);

            int processed = 0;
            int withPrice = 0;
            int noPrice = 0;

            // Step 2: Process each row using the same logic as real Calculator
            foreach (var row in filteredRows)
            {
                processed++;
                var snappshopId = row.ElementAtOrDefault(snappShopIdIndex)?.ToString()?.Trim();
                var color = row.ElementAtOrDefault(snappShopColorIndex)?.ToString()?.Trim();

                if (string.IsNullOrEmpty(snappshopId))
                {
                    continue;
                }

                try
                {
                    // Step 3: Get supplier prices using the same method as real Calculator
                    var priceList = await _price.GetPriceListFromCrawlerDBAsync(row);

                    if (priceList == null || !priceList.Any(kv => kv.Value != null && kv.Value.BuyPrice > 0))
                    {
                        // No supplier price found
                        results.Add(new QaCalculatorResult
                        {
                            SnappshopId = snappshopId,
                            ErrorFlag = "No supplier price in DB"
                        });
                        noPrice++;
                        continue;
                    }

                    // Find the best (lowest) supplier price
                    var bestSupplier = priceList
                        .Where(kv => kv.Value != null && kv.Value.BuyPrice > 0)
                        .OrderBy(kv => kv.Value!.BuyPrice)
                        .FirstOrDefault();

                    if (bestSupplier.Value == null)
                    {
                        results.Add(new QaCalculatorResult
                        {
                            SnappshopId = snappshopId,
                            ErrorFlag = "No valid supplier price"
                        });
                        noPrice++;
                        continue;
                    }

                    var supplierPrice = bestSupplier.Value.BuyPrice;
                    var supplierName = bestSupplier.Key.ToString();

                    // Step 4: Calculate final price using the same Engine logic
                    var enginePrice = new Engine().CalculateSnappShopPrice(
                        priceList,
                        _settings,
                        extraPrice: null,
                        categoryProfile: null,
                        buyPriceOverride: supplierPrice);

                    if (enginePrice == null)
                    {
                        results.Add(new QaCalculatorResult
                        {
                            SnappshopId = snappshopId,
                            SupplierName = supplierName,
                            SupplierPrice = supplierPrice,
                            ErrorFlag = "Engine returned null"
                        });
                        noPrice++;
                        continue;
                    }

                    // Build successful QA result
                    results.Add(new QaCalculatorResult
                    {
                        SnappshopId = snappshopId,
                        SupplierName = supplierName,
                        SupplierPrice = supplierPrice,
                        LastCrawledAt = bestSupplier.Value.LastCrawledAtUtc,
                        SnappshopFinalPrice = enginePrice.SellingPrice,
                        WinBuyBox = null, // Would need competitor data
                        WinAdi = null,
                        WinbSarfe = null,
                        WinExpress = null,
                        ErrorFlag = null
                    });
                    withPrice++;

                    if (processed % 50 == 0)
                    {
                        _logger.Warning("CalculatorQaService: Processed {Processed}/{Total} rows...",
                            processed, filteredRows.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "CalculatorQaService: Error processing row for SnappshopID={Id}", snappshopId);
                    results.Add(new QaCalculatorResult
                    {
                        SnappshopId = snappshopId,
                        ErrorFlag = $"Error: {ex.Message}"
                    });
                }
            }

            _logger.Warning("CalculatorQaService: Completed. Processed={Processed}, WithPrice={WithPrice}, NoPrice={NoPrice}",
                processed, withPrice, noPrice);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "CalculatorQaService: Failed to build QA results");
            throw;
        }

        return results;
    }

    #region CSV Fallback
    private List<List<object>> LoadValuesFromCsv(string path)
    {
        var result = new List<List<object>>();

        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                _logger.Error("CalculatorQaService: CsvPath is null or empty.");
                return result;
            }

            if (!File.Exists(path))
            {
                _logger.Error("CalculatorQaService: CSV file not found at path: {Path}", path);
                return result;
            }

            using var reader = new StreamReader(path, Encoding.UTF8);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var columns = ParseCsvLine(line);
                var row = columns.Cast<object>().ToList();
                result.Add(row);
            }

            _logger.Information("CalculatorQaService: Loaded {RowCount} rows from CSV file: {Path}",
                result.Count, path);
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("CalculatorQaService: Error while reading CSV. {Message}", msg);
        }

        return result;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var values = new List<string>();
        if (string.IsNullOrEmpty(line))
            return values;

        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    // "" => "
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                values.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        values.Add(sb.ToString());
        return values;
    }
    #endregion
}
