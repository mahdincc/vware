using System.Diagnostics;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Serilog;

namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// QA sink that writes Calculator results to Google Sheets SnappShopQA tab.
///
/// Target Sheet: https://docs.google.com/spreadsheets/d/1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0/edit?gid=97061190#gid=97061190
/// Sheet Tab: SnappShopQA
///
/// Column Mapping:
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
public class GoogleSheetsQaSink : ICalculatorResultSink
{
    private const string SpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0";
    private const string SheetName = "SnappShopQA";

    // Column indices (0-based)
    private const int ColA_SnappShopId = 0;   // Key column
    private const int ColG_SupplierName = 6;
    private const int ColH_SupplierPrice = 7;
    private const int ColI_CrawledAt = 8;
    private const int ColJ_FinalPrice = 9;
    private const int ColK_WinBuyBox = 10;
    private const int ColL_WinAdi = 11;
    private const int ColM_WinSarfe = 12;
    private const int ColN_WinExpress = 13;
    private const int ColQ_SyncMethod = 16;
    private const int ColR_PricingMethod = 17;
    private const int ColS_ErrorFlag = 18;

    private const int BatchSize = 200; // Cells per batch request
    private const int MaxRetries = 3;
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(1);

    private static readonly Serilog.ILogger _logger = Log.ForContext<GoogleSheetsQaSink>();

    private readonly SheetsService? _sheetsService;

    public string Name => "GoogleSheetsQaSink";
    public RunMode Mode => RunMode.QA;

    public GoogleSheetsQaSink(string? credentialsPath = null)
    {
        var actualPath = credentialsPath ?? GetDefaultCredentialsPath();

        if (File.Exists(actualPath))
        {
            try
            {
                var credential = GoogleCredential
                    .FromFile(actualPath)
                    .CreateScoped(SheetsService.Scope.Spreadsheets);

                _sheetsService = new SheetsService(new BaseClientService.Initializer
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "VWare Calculator QA"
                });

                _logger.Information("{Sink}: Initialized with credentials from {Path}", Name, actualPath);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Sink}: Failed to initialize Google Sheets service", Name);
            }
        }
        else
        {
            _logger.Warning("{Sink}: Credentials file not found at {Path}", Name, actualPath);
        }
    }

    private static string GetDefaultCredentialsPath()
    {
        var paths = new[]
        {
            @"D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "google-credentials.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "credentials", "vware-gsheet-integration-2a92b1ad3771.json"),
            @"D:\Games\V Ware\codex\VWare\Data\google-credentials.json"
        };

        return paths.FirstOrDefault(File.Exists) ?? paths[0];
    }

    public async Task<SinkResult> SaveAsync(IReadOnlyList<CalculatorQaRow> rows, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        if (_sheetsService == null)
        {
            return SinkResult.Fail("Google Sheets service not initialized. Check credentials file.");
        }

        if (rows.Count == 0)
        {
            _logger.Information("{Sink}: No rows to write", Name);
            return SinkResult.Ok(0);
        }

        try
        {
            _logger.Information("{Sink}: Starting QA export to {Sheet}. Rows to process: {Count}",
                Name, SheetName, rows.Count);

            // Step 1: Read Column A to build row index lookup
            var rowLookup = await BuildRowLookupAsync(ct);
            if (rowLookup == null || rowLookup.Count == 0)
            {
                return SinkResult.Fail("Could not read SnappShopID column from sheet or sheet is empty.");
            }

            _logger.Information("{Sink}: Found {Count} rows with SnappShopID in sheet", Name, rowLookup.Count);

            // Step 2: Build cell updates
            var updates = new List<ValueRange>();
            int matched = 0;
            int missing = 0;

            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(row.SnappShopId))
                {
                    missing++;
                    continue;
                }

                if (rowLookup.TryGetValue(row.SnappShopId, out var rowIndex))
                {
                    updates.AddRange(BuildCellUpdates(row, rowIndex));
                    matched++;
                }
                else
                {
                    _logger.Debug("{Sink}: No row found for SnappShopID={Id}", Name, row.SnappShopId);
                    missing++;
                }
            }

            _logger.Information("{Sink}: Matched {Matched} rows, Missing {Missing} rows. Total updates: {Updates}",
                Name, matched, missing, updates.Count);

            // Step 3: Batch write with retry
            int written = 0;
            int failed = 0;

            if (updates.Count > 0)
            {
                var result = await BatchWriteWithRetryAsync(updates, ct);
                written = result.written;
                failed = result.failed;
            }

            sw.Stop();

            _logger.Information("{Sink}: QA export completed. Written={Written}, Failed={Failed}, Duration={Duration}ms",
                Name, written, failed, sw.ElapsedMilliseconds);

            return new SinkResult
            {
                Success = failed == 0,
                RowsWritten = written,
                RowsMatched = matched,
                RowsMissing = missing,
                RowsFailed = failed,
                Duration = sw.Elapsed
            };
        }
        catch (OperationCanceledException)
        {
            _logger.Warning("{Sink}: Export cancelled", Name);
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.Error(ex, "{Sink}: Export failed", Name);
            return SinkResult.Fail(ex.Message, duration: sw.Elapsed);
        }
    }

    private async Task<Dictionary<string, int>?> BuildRowLookupAsync(CancellationToken ct)
    {
        var range = $"'{SheetName}'!A:A";
        var request = _sheetsService!.Spreadsheets.Values.Get(SpreadsheetId, range);
        var response = await request.ExecuteAsync(ct);

        if (response.Values == null || response.Values.Count <= 1)
        {
            return null;
        }

        var lookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Skip header row (index 0), data starts at index 1 which is row 2 in sheet
        for (int i = 1; i < response.Values.Count; i++)
        {
            var row = response.Values[i];
            if (row.Count > 0)
            {
                var snappShopId = row[0]?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(snappShopId))
                {
                    lookup[snappShopId] = i + 1; // +1 because sheet rows are 1-based
                }
            }
        }

        return lookup;
    }

    private List<ValueRange> BuildCellUpdates(CalculatorQaRow row, int rowIndex)
    {
        var updates = new List<ValueRange>();

        void AddCell(int colIndex, object? value)
        {
            var colLetter = GetColumnLetter(colIndex);
            var range = $"'{SheetName}'!{colLetter}{rowIndex}";
            updates.Add(new ValueRange
            {
                Range = range,
                Values = new List<IList<object>> { new List<object> { value ?? string.Empty } }
            });
        }

        // Write all QA columns
        AddCell(ColG_SupplierName, row.SupplierName ?? string.Empty);
        AddCell(ColH_SupplierPrice, row.SupplierPrice > 0 ? row.SupplierPrice : string.Empty);
        AddCell(ColI_CrawledAt, row.FormatCrawledAt());
        AddCell(ColJ_FinalPrice, row.FinalPrice > 0 ? row.FinalPrice : string.Empty);
        AddCell(ColK_WinBuyBox, row.WinBuyBox);
        AddCell(ColL_WinAdi, row.WinAdi);
        AddCell(ColM_WinSarfe, row.WinSarfe);
        AddCell(ColN_WinExpress, row.WinExpress);
        AddCell(ColQ_SyncMethod, row.SyncMethod);
        AddCell(ColR_PricingMethod, row.PricingMethod);
        AddCell(ColS_ErrorFlag, row.ErrorFlag);

        return updates;
    }

    private async Task<(int written, int failed)> BatchWriteWithRetryAsync(
        List<ValueRange> updates, CancellationToken ct)
    {
        int totalWritten = 0;
        int totalFailed = 0;

        // Process in batches
        for (int i = 0; i < updates.Count; i += BatchSize)
        {
            ct.ThrowIfCancellationRequested();

            var batch = updates.Skip(i).Take(BatchSize).ToList();
            var success = false;
            var retryDelay = InitialRetryDelay;

            for (int attempt = 1; attempt <= MaxRetries && !success; attempt++)
            {
                try
                {
                    var batchRequest = new BatchUpdateValuesRequest
                    {
                        Data = batch,
                        ValueInputOption = "USER_ENTERED"
                    };

                    var request = _sheetsService!.Spreadsheets.Values.BatchUpdate(batchRequest, SpreadsheetId);
                    await request.ExecuteAsync(ct);

                    totalWritten += batch.Count;
                    success = true;

                    _logger.Debug("{Sink}: Batch {Start}-{End} of {Total} written successfully",
                        Name, i + 1, Math.Min(i + BatchSize, updates.Count), updates.Count);
                }
                catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    _logger.Warning("{Sink}: Rate limited. Attempt {Attempt}/{Max}. Waiting {Delay}s",
                        Name, attempt, MaxRetries, retryDelay.TotalSeconds);

                    if (attempt < MaxRetries)
                    {
                        await Task.Delay(retryDelay, ct);
                        retryDelay *= 2; // Exponential backoff
                    }
                    else
                    {
                        totalFailed += batch.Count;
                        _logger.Error("{Sink}: Batch {Start}-{End} failed after {Max} retries",
                            Name, i + 1, Math.Min(i + BatchSize, updates.Count), MaxRetries);
                    }
                }
                catch (Exception ex)
                {
                    totalFailed += batch.Count;
                    _logger.Error(ex, "{Sink}: Batch {Start}-{End} failed",
                        Name, i + 1, Math.Min(i + BatchSize, updates.Count));
                    break; // Don't retry on non-rate-limit errors
                }
            }
        }

        return (totalWritten, totalFailed);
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
}
