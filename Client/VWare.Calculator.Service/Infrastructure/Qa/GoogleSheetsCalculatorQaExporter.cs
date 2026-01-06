using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Serilog;

namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Exports Calculator QA results to Google Sheets.
/// Target: SnappShop - Data Model sheet.
/// Matches rows by SnappshopID (User) only.
/// </summary>
public class GoogleSheetsCalculatorQaExporter
{
    private const string SpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0";
    private const string SheetName = "SnappShop - Data Model";

    private static readonly Serilog.ILogger _logger = Log.ForContext<GoogleSheetsCalculatorQaExporter>();

    private readonly SheetsService? _sheetsService;

    // Column mapping - these will be determined dynamically from header row
    // Note: Column names are normalized (newlines replaced with spaces) for matching
    private Dictionary<string, int> _columnIndices = new(StringComparer.OrdinalIgnoreCase);

    // Required columns for matching and writing (normalized names - spaces instead of newlines)
    private const string ColSnappshopIdUser = "SnappshopID (User)";
    private const string ColSupplierNameVWare = "SupplierName (VWare)";
    private const string ColSupplierPriceVWare = "SupplierPrice (VWare)";
    private const string ColLastCrawledAtVWare = "LastCrawledAt (VWare)";
    private const string ColSnappshopFinalPriceVWare = "SnappshopFinalPrice (VWare)";
    private const string ColWinBuyBoxVWare = "WinBuyBox (VWare)";
    private const string ColWinAdiVWare = "WinAdi (VWare)";
    private const string ColWinbSarfeVWare = "WinbSarfe (VWare)";
    private const string ColWinExpressVWare = "WinExpress (VWare)";
    private const string ColErrorFlagVWare = "ErrorFlag (VWare)";

    /// <summary>
    /// Normalizes column name by replacing newlines with spaces and trimming.
    /// Google Sheets sometimes has multi-line headers like "SnappshopID\n(User)".
    /// </summary>
    private static string NormalizeColumnName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        return name.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
    }

    public GoogleSheetsCalculatorQaExporter(string? credentialsPath = null)
    {
        var actualCredentialsPath = credentialsPath ?? GetDefaultCredentialsPath();

        if (File.Exists(actualCredentialsPath))
        {
            try
            {
                var credential = GoogleCredential
                    .FromFile(actualCredentialsPath)
                    .CreateScoped(SheetsService.Scope.Spreadsheets);

                _sheetsService = new SheetsService(new BaseClientService.Initializer
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "VWare Calculator QA"
                });

                _logger.Information("GoogleSheetsCalculatorQaExporter: Initialized with credentials from {Path}", actualCredentialsPath);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "GoogleSheetsCalculatorQaExporter: Failed to initialize Google Sheets service");
            }
        }
        else
        {
            _logger.Warning("GoogleSheetsCalculatorQaExporter: Credentials file not found at {Path}", actualCredentialsPath);
        }
    }

    private static string GetDefaultCredentialsPath()
    {
        var paths = new[]
        {
            // Primary: VWare.SnappShop.Service credentials
            @"D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json",
            // Fallback locations
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "google-credentials.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "credentials", "vware-gsheet-integration-2a92b1ad3771.json"),
            @"D:\Games\V Ware\codex\VWare\Data\google-credentials.json"
        };

        return paths.FirstOrDefault(File.Exists) ?? paths[0];
    }

    /// <summary>
    /// Exports QA results to the Google Sheet.
    /// Clears all VWare columns first, then matches by SnappshopID (User) and writes fresh data.
    /// </summary>
    public async Task<ExportResult> ExportAsync(List<QaCalculatorResult> results)
    {
        if (_sheetsService == null)
        {
            return new ExportResult
            {
                Success = false,
                Error = "Google Sheets service not initialized. Check credentials file.",
                RecordsProcessed = 0
            };
        }

        if (!results.Any())
        {
            _logger.Information("GoogleSheetsCalculatorQaExporter: No results to export");
            return new ExportResult
            {
                Success = true,
                RecordsProcessed = 0
            };
        }

        try
        {
            // Read sheet to get header row and existing data
            var (headerRow, dataRows) = await ReadSheetDataAsync();

            if (headerRow == null || !headerRow.Any())
            {
                return new ExportResult
                {
                    Success = false,
                    Error = "Could not read header row from sheet",
                    RecordsProcessed = 0
                };
            }

            // Build column index map from header row
            BuildColumnIndices(headerRow);

            // Validate required columns exist before clearing
            var missingColumns = ValidateRequiredColumns();
            if (missingColumns.Any())
            {
                _logger.Warning("GoogleSheetsCalculatorQaExporter: Missing columns. Available columns: {Available}",
                    string.Join(", ", _columnIndices.Keys));
                return new ExportResult
                {
                    Success = false,
                    Error = $"Missing required columns: {string.Join(", ", missingColumns)}",
                    RecordsProcessed = 0
                };
            }

            // Clear all VWare columns before writing fresh data
            _logger.Information("GoogleSheetsCalculatorQaExporter: Clearing VWare columns before writing fresh data...");
            await ClearVWareColumnsAsync(dataRows.Count);
            _logger.Information("GoogleSheetsCalculatorQaExporter: VWare columns cleared");

            // Note: We don't need to re-read the sheet since we only cleared VWare columns,
            // and the SnappshopID column (used for row lookup) is unchanged.

            // Log available columns
            _logger.Information("GoogleSheetsCalculatorQaExporter: Found {Count} columns in sheet. Available: {Columns}",
                _columnIndices.Count,
                string.Join(", ", _columnIndices.Keys.Take(30)));

            // Build SnappshopID -> row index lookup (1-based, row 1 is header)
            var snappshopIdColumn = _columnIndices[ColSnappshopIdUser];
            var rowLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dataRows.Count; i++)
            {
                var row = dataRows[i];
                if (row.Count > snappshopIdColumn)
                {
                    var snappshopId = row[snappshopIdColumn]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(snappshopId))
                    {
                        rowLookup[snappshopId] = i + 2; // +2 because: 1-based index + skip header row
                    }
                }
            }

            _logger.Information("GoogleSheetsCalculatorQaExporter: Found {Count} rows with SnappshopID in sheet", rowLookup.Count);

            // Build updates
            var updates = new List<ValueRange>();
            int matched = 0;
            int notFound = 0;

            foreach (var result in results)
            {
                if (string.IsNullOrEmpty(result.SnappshopId))
                {
                    notFound++;
                    continue;
                }

                if (rowLookup.TryGetValue(result.SnappshopId, out var rowIndex))
                {
                    var rowUpdates = BuildRowUpdates(result, rowIndex);
                    updates.AddRange(rowUpdates);
                    matched++;
                }
                else
                {
                    _logger.Debug("GoogleSheetsCalculatorQaExporter: No row found for SnappshopID={Id}", result.SnappshopId);
                    notFound++;
                }
            }

            if (updates.Any())
            {
                await BatchUpdateAsync(updates);
            }

            _logger.Information("GoogleSheetsCalculatorQaExporter: Export complete. Matched={Matched}, NotFound={NotFound}, Updates={Updates}",
                matched, notFound, updates.Count);

            return new ExportResult
            {
                Success = true,
                RecordsProcessed = matched,
                RecordsNotFound = notFound
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "GoogleSheetsCalculatorQaExporter: Export failed");
            return new ExportResult
            {
                Success = false,
                Error = ex.Message,
                RecordsProcessed = 0
            };
        }
    }

    private async Task<(IList<object>? headerRow, IList<IList<object>> dataRows)> ReadSheetDataAsync()
    {
        var range = $"'{SheetName}'!A:AZ";
        var request = _sheetsService!.Spreadsheets.Values.Get(SpreadsheetId, range);
        var response = await request.ExecuteAsync();

        if (response.Values == null || !response.Values.Any())
        {
            return (null, new List<IList<object>>());
        }

        var headerRow = response.Values[0];
        var dataRows = response.Values.Skip(1).ToList();

        _logger.Information("GoogleSheetsCalculatorQaExporter: Read {HeaderCount} columns, {DataCount} data rows",
            headerRow.Count, dataRows.Count);

        return (headerRow, dataRows);
    }

    private void BuildColumnIndices(IList<object> headerRow)
    {
        _columnIndices.Clear();

        for (int i = 0; i < headerRow.Count; i++)
        {
            var rawHeaderName = headerRow[i]?.ToString();
            var normalizedName = NormalizeColumnName(rawHeaderName);
            if (!string.IsNullOrEmpty(normalizedName))
            {
                _columnIndices[normalizedName] = i;
            }
        }

        _logger.Debug("GoogleSheetsCalculatorQaExporter: Built column indices for {Count} columns", _columnIndices.Count);
    }

    private List<string> ValidateRequiredColumns()
    {
        var required = new[]
        {
            ColSnappshopIdUser,
            ColSupplierNameVWare,
            ColSupplierPriceVWare,
            ColLastCrawledAtVWare,
            ColSnappshopFinalPriceVWare,
            ColWinBuyBoxVWare,
            ColWinAdiVWare,
            ColWinbSarfeVWare,
            ColWinExpressVWare,
            ColErrorFlagVWare
        };

        return required.Where(col => !_columnIndices.ContainsKey(col)).ToList();
    }

    private List<ValueRange> BuildRowUpdates(QaCalculatorResult result, int rowIndex)
    {
        var updates = new List<ValueRange>();

        void AddUpdate(string columnName, object? value)
        {
            if (_columnIndices.TryGetValue(columnName, out var colIndex))
            {
                var colLetter = GetColumnLetter(colIndex);
                var range = $"'{SheetName}'!{colLetter}{rowIndex}";
                updates.Add(new ValueRange
                {
                    Range = range,
                    Values = new List<IList<object>> { new List<object> { value ?? string.Empty } }
                });
            }
        }

        // Write all VWare columns (overwrite policy)
        AddUpdate(ColSupplierNameVWare, result.SupplierName ?? string.Empty);
        AddUpdate(ColSupplierPriceVWare, QaCalculatorResult.FormatPrice(result.SupplierPrice));
        AddUpdate(ColLastCrawledAtVWare, QaCalculatorResult.FormatDateTime(result.LastCrawledAt));
        AddUpdate(ColSnappshopFinalPriceVWare, QaCalculatorResult.FormatPrice(result.SnappshopFinalPrice));
        AddUpdate(ColWinBuyBoxVWare, result.WinBuyBox?.ToString() ?? string.Empty);
        AddUpdate(ColWinAdiVWare, result.WinAdi?.ToString() ?? string.Empty);
        AddUpdate(ColWinbSarfeVWare, result.WinbSarfe?.ToString() ?? string.Empty);
        AddUpdate(ColWinExpressVWare, result.WinExpress?.ToString() ?? string.Empty);
        AddUpdate(ColErrorFlagVWare, result.ErrorFlag ?? string.Empty);

        return updates;
    }

    private async Task BatchUpdateAsync(List<ValueRange> updates)
    {
        const int batchSize = 500; // Google Sheets API limit

        for (int i = 0; i < updates.Count; i += batchSize)
        {
            var batch = updates.Skip(i).Take(batchSize).ToList();

            var batchRequest = new BatchUpdateValuesRequest
            {
                Data = batch,
                ValueInputOption = "USER_ENTERED"
            };

            var request = _sheetsService!.Spreadsheets.Values.BatchUpdate(batchRequest, SpreadsheetId);
            await request.ExecuteAsync();

            _logger.Debug("GoogleSheetsCalculatorQaExporter: Updated batch {Start}-{End} of {Total}",
                i + 1, Math.Min(i + batchSize, updates.Count), updates.Count);
        }
    }

    /// <summary>
    /// Clears all VWare columns in the sheet (excluding header row).
    /// This ensures old data is removed before writing fresh data.
    /// </summary>
    private async Task ClearVWareColumnsAsync(int dataRowCount)
    {
        if (dataRowCount <= 0)
        {
            _logger.Information("GoogleSheetsCalculatorQaExporter: No data rows to clear");
            return;
        }

        var vwareColumns = new[]
        {
            ColSupplierNameVWare,
            ColSupplierPriceVWare,
            ColLastCrawledAtVWare,
            ColSnappshopFinalPriceVWare,
            ColWinBuyBoxVWare,
            ColWinAdiVWare,
            ColWinbSarfeVWare,
            ColWinExpressVWare,
            ColErrorFlagVWare
        };

        foreach (var columnName in vwareColumns)
        {
            if (_columnIndices.TryGetValue(columnName, out var colIndex))
            {
                var colLetter = GetColumnLetter(colIndex);
                // Clear from row 2 (skip header) to the last data row
                var range = $"'{SheetName}'!{colLetter}2:{colLetter}{dataRowCount + 1}";

                // Use ClearValuesRequest for efficient clearing
                var clearRequest = _sheetsService!.Spreadsheets.Values.Clear(
                    new ClearValuesRequest(),
                    SpreadsheetId,
                    range);

                await clearRequest.ExecuteAsync();

                _logger.Debug("GoogleSheetsCalculatorQaExporter: Cleared column {Column} ({Letter})",
                    columnName, colLetter);
            }
        }

        _logger.Information("GoogleSheetsCalculatorQaExporter: Cleared {Count} VWare columns ({Rows} rows each)",
            vwareColumns.Length, dataRowCount);
    }

    private static string GetColumnLetter(int columnIndex)
    {
        string letter = "";
        int temp = columnIndex;
        while (temp >= 0)
        {
            letter = (char)('A' + temp % 26) + letter;
            temp = temp / 26 - 1;
        }
        return letter;
    }

    public record ExportResult
    {
        public bool Success { get; init; }
        public string? Error { get; init; }
        public int RecordsProcessed { get; init; }
        public int RecordsNotFound { get; init; }
    }
}
