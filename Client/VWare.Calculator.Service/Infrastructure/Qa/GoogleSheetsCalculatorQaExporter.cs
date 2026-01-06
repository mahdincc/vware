using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Serilog;

namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Exports Calculator QA results to Google Sheets SnappShopQA tab.
/// Uses fixed column indices matching GoogleSheetsQaSink layout.
///
/// Column Mapping (same as GoogleSheetsQaSink):
/// - Column A (0): SnappShopID (key for matching)
/// - Column G (6): SupplierName
/// - Column H (7): SupplierPrice
/// - Column I (8): CrawledAt
/// - Column J (9): SnappshopFinalPrice
/// - Column K (10): WinBuyBox (0/1)
/// - Column L (11): WinAdi (0/1)
/// - Column M (12): WinSarfe (0/1)
/// - Column N (13): WinExpress (0/1)
/// - Column S (18): ErrorFlag
/// </summary>
public class GoogleSheetsCalculatorQaExporter
{
    private const string SpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0";
    private const string SheetName = "SnappShopQA";

    // Fixed column indices (0-based) - same as GoogleSheetsQaSink
    private const int ColA_SnappShopId = 0;   // Key column
    private const int ColG_SupplierName = 6;
    private const int ColH_SupplierPrice = 7;
    private const int ColI_CrawledAt = 8;
    private const int ColJ_FinalPrice = 9;
    private const int ColK_WinBuyBox = 10;
    private const int ColL_WinAdi = 11;
    private const int ColM_WinSarfe = 12;
    private const int ColN_WinExpress = 13;
    private const int ColS_ErrorFlag = 18;

    // Columns to clear before writing
    private static readonly int[] VWareColumns = new[]
    {
        ColG_SupplierName,
        ColH_SupplierPrice,
        ColI_CrawledAt,
        ColJ_FinalPrice,
        ColK_WinBuyBox,
        ColL_WinAdi,
        ColM_WinSarfe,
        ColN_WinExpress,
        ColS_ErrorFlag
    };

    // Retry settings for rate limiting
    private const int MaxRetries = 3;
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(2);

    private static readonly Serilog.ILogger _logger = Log.ForContext<GoogleSheetsCalculatorQaExporter>();

    private readonly SheetsService? _sheetsService;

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
    /// Clears output columns first, then matches by SnappShopID and writes fresh data.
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
            // Read sheet to get existing data (column A for SnappShopID matching)
            var dataRows = await ReadSheetDataAsync();

            if (dataRows == null || !dataRows.Any())
            {
                return new ExportResult
                {
                    Success = false,
                    Error = "Could not read data from sheet or sheet is empty",
                    RecordsProcessed = 0
                };
            }

            _logger.Information("GoogleSheetsCalculatorQaExporter: Read {Count} data rows from sheet", dataRows.Count);

            // Clear output columns before writing fresh data
            _logger.Information("GoogleSheetsCalculatorQaExporter: Clearing output columns before writing fresh data...");
            await ClearOutputColumnsAsync(dataRows.Count);
            _logger.Information("GoogleSheetsCalculatorQaExporter: Output columns cleared");

            // Build SnappShopID -> row index lookup (1-based, row 1 is header)
            var rowLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dataRows.Count; i++)
            {
                var row = dataRows[i];
                if (row.Count > ColA_SnappShopId)
                {
                    var snappshopId = row[ColA_SnappShopId]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(snappshopId))
                    {
                        rowLookup[snappshopId] = i + 2; // +2 because: 1-based index + skip header row
                    }
                }
            }

            _logger.Information("GoogleSheetsCalculatorQaExporter: Found {Count} rows with SnappShopID in sheet", rowLookup.Count);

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
                    _logger.Debug("GoogleSheetsCalculatorQaExporter: No row found for SnappShopID={Id}", result.SnappshopId);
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

    private async Task<IList<IList<object>>?> ReadSheetDataAsync()
    {
        // Read columns A through S (covers all needed columns)
        var range = $"'{SheetName}'!A:S";
        var request = _sheetsService!.Spreadsheets.Values.Get(SpreadsheetId, range);
        var response = await request.ExecuteAsync();

        if (response.Values == null || response.Values.Count <= 1)
        {
            return null;
        }

        // Skip header row (row 0)
        var dataRows = response.Values.Skip(1).ToList();

        _logger.Information("GoogleSheetsCalculatorQaExporter: Read {DataCount} data rows",
            dataRows.Count);

        return dataRows;
    }

    private List<ValueRange> BuildRowUpdates(QaCalculatorResult result, int rowIndex)
    {
        var updates = new List<ValueRange>();

        void AddUpdate(int colIndex, object? value)
        {
            var colLetter = GetColumnLetter(colIndex);
            var range = $"'{SheetName}'!{colLetter}{rowIndex}";
            updates.Add(new ValueRange
            {
                Range = range,
                Values = new List<IList<object>> { new List<object> { value ?? string.Empty } }
            });
        }

        // Write all output columns
        AddUpdate(ColG_SupplierName, result.SupplierName ?? string.Empty);
        AddUpdate(ColH_SupplierPrice, QaCalculatorResult.FormatPrice(result.SupplierPrice));
        AddUpdate(ColI_CrawledAt, QaCalculatorResult.FormatDateTime(result.LastCrawledAt));
        AddUpdate(ColJ_FinalPrice, QaCalculatorResult.FormatPrice(result.SnappshopFinalPrice));
        AddUpdate(ColK_WinBuyBox, result.WinBuyBox?.ToString() ?? string.Empty);
        AddUpdate(ColL_WinAdi, result.WinAdi?.ToString() ?? string.Empty);
        AddUpdate(ColM_WinSarfe, result.WinbSarfe?.ToString() ?? string.Empty);
        AddUpdate(ColN_WinExpress, result.WinExpress?.ToString() ?? string.Empty);
        AddUpdate(ColS_ErrorFlag, result.ErrorFlag ?? string.Empty);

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

            await ExecuteWithRetryAsync(async () =>
            {
                var request = _sheetsService!.Spreadsheets.Values.BatchUpdate(batchRequest, SpreadsheetId);
                await request.ExecuteAsync();
            }, $"batch update {i + 1}-{Math.Min(i + batchSize, updates.Count)}");

            _logger.Debug("GoogleSheetsCalculatorQaExporter: Updated batch {Start}-{End} of {Total}",
                i + 1, Math.Min(i + batchSize, updates.Count), updates.Count);

            // Add delay between batches to avoid rate limiting
            if (i + batchSize < updates.Count)
            {
                await Task.Delay(1000);
            }
        }
    }

    private async Task ExecuteWithRetryAsync(Func<Task> action, string operationName)
    {
        var delay = InitialRetryDelay;

        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                await action();
                return;
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.TooManyRequests && attempt < MaxRetries)
            {
                _logger.Warning("GoogleSheetsCalculatorQaExporter: Rate limited on {Operation}, attempt {Attempt}/{MaxRetries}. Waiting {Delay}s...",
                    operationName, attempt, MaxRetries, delay.TotalSeconds);
                await Task.Delay(delay);
                delay = TimeSpan.FromTicks(delay.Ticks * 2); // Exponential backoff
            }
        }
    }

    /// <summary>
    /// Clears all output columns in the sheet (excluding header row).
    /// This ensures old data is removed before writing fresh data.
    /// </summary>
    private async Task ClearOutputColumnsAsync(int dataRowCount)
    {
        if (dataRowCount <= 0)
        {
            _logger.Information("GoogleSheetsCalculatorQaExporter: No data rows to clear");
            return;
        }

        foreach (var colIndex in VWareColumns)
        {
            var colLetter = GetColumnLetter(colIndex);
            // Clear from row 2 (skip header) to the last data row
            var range = $"'{SheetName}'!{colLetter}2:{colLetter}{dataRowCount + 1}";

            await ExecuteWithRetryAsync(async () =>
            {
                var clearRequest = _sheetsService!.Spreadsheets.Values.Clear(
                    new ClearValuesRequest(),
                    SpreadsheetId,
                    range);
                await clearRequest.ExecuteAsync();
            }, $"clear column {colLetter}");

            _logger.Debug("GoogleSheetsCalculatorQaExporter: Cleared column {Letter}", colLetter);

            // Add small delay between column clears to avoid rate limiting
            await Task.Delay(200);
        }

        _logger.Information("GoogleSheetsCalculatorQaExporter: Cleared {Count} output columns ({Rows} rows each)",
            VWareColumns.Length, dataRowCount);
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
