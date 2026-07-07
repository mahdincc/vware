using System.Diagnostics;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// QA sink that writes TapsiShop results to Google Sheets TapsiShopQA tab.
///
/// Target Sheet: https://docs.google.com/spreadsheets/d/1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0/edit?gid=1659926833
/// Sheet Tab: TapsiShopQA
///
/// Column Mapping (append-only):
/// - Column A: RunId
/// - Column B: Timestamp (UTC)
/// - Column C: TimestampLocal (Tehran)
/// - Column D: SKU
/// - Column E: HSIN
/// - Column F: SupplierName
/// - Column G: SupplierPriceToman
/// - Column H: SupplierPriceRial
/// - Column I: CrawledAt
/// - Column J: TargetOriginalPrice
/// - Column K: TargetSpecialPrice
/// - Column L: TargetStock
/// - Column M: GuardVerdict
/// - Column N: GuardReason
/// - Column O: DiffDetected
/// - Column P: RemoteOriginalPrice
/// - Column Q: RemoteSpecialPrice
/// - Column R: RemoteStock
/// - Column S: ReferenceCode
/// - Column T: ApiResult
/// - Column U: ApiMessage
/// - Column V: RetryCount
/// - Column W: TokenRefreshed
/// - Column X: CategoryKey
/// - Column Y: AchievedMarginPercent
/// - Column Z: ErrorFlag
/// </summary>
public sealed class TapsiGoogleSheetsQaSink : ITapsiQaSink
{
    private const string DefaultSpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0";
    private const string DefaultSheetName = "TapsiShopQA";

    private const int BatchSize = 100; // Rows per batch request
    private const int MaxRetries = 3;
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(1);

    private static readonly Serilog.ILogger _logger = Log.ForContext<TapsiGoogleSheetsQaSink>();

    private readonly SheetsService? _sheetsService;
    private readonly string _spreadsheetId;
    private readonly string _sheetName;

    public string Name => "TapsiGoogleSheetsQaSink";
    public TapsiRunMode Mode => TapsiRunMode.QA;

    public TapsiGoogleSheetsQaSink(
        IOptions<TapsiQaSheetOptions>? options = null,
        string? credentialsPath = null)
    {
        var opts = options?.Value ?? new TapsiQaSheetOptions();
        _spreadsheetId = string.IsNullOrWhiteSpace(opts.SpreadsheetId) ? DefaultSpreadsheetId : opts.SpreadsheetId;
        _sheetName = string.IsNullOrWhiteSpace(opts.SheetName) ? DefaultSheetName : opts.SheetName;

        var actualPath = credentialsPath ?? opts.CredentialsPath ?? GetDefaultCredentialsPath();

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
                    ApplicationName = "VWare TapsiShop QA"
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
            @"D:\Games\V_Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "google-credentials.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "credentials", "vware-gsheet-integration-2a92b1ad3771.json"),
            @"D:\Games\V_Ware\codex\VWare\Data\google-credentials.json"
        };

        return paths.FirstOrDefault(File.Exists) ?? paths[0];
    }

    public async Task<TapsiSinkResult> SaveAsync(IReadOnlyList<TapsiQaRow> rows, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        if (_sheetsService == null)
        {
            return TapsiSinkResult.Fail("Google Sheets service not initialized. Check credentials file.");
        }

        if (rows.Count == 0)
        {
            _logger.Information("{Sink}: No rows to write", Name);
            return TapsiSinkResult.Ok(0);
        }

        try
        {
            _logger.Information("{Sink}: Starting QA export to {Sheet}. Rows to process: {Count}",
                Name, _sheetName, rows.Count);

            // Build all row values for append
            var allValues = new List<IList<object>>();
            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();
                allValues.Add(BuildRowValues(row));
            }

            // Batch append with retry
            int written = 0;
            int failed = 0;

            for (int i = 0; i < allValues.Count; i += BatchSize)
            {
                ct.ThrowIfCancellationRequested();

                var batch = allValues.Skip(i).Take(BatchSize).ToList();
                var result = await AppendBatchWithRetryAsync(batch, ct);
                written += result.written;
                failed += result.failed;
            }

            sw.Stop();

            _logger.Information("{Sink}: QA export completed. Written={Written}, Failed={Failed}, Duration={Duration}ms",
                Name, written, failed, sw.ElapsedMilliseconds);

            return new TapsiSinkResult
            {
                Success = failed == 0,
                RowsWritten = written,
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
            return TapsiSinkResult.Fail(ex.Message, duration: sw.Elapsed);
        }
    }

    /// <summary>
    /// Builds a row of values in sheet column order (A-Z).
    /// </summary>
    private static IList<object> BuildRowValues(TapsiQaRow row)
    {
        return new List<object>
        {
            row.RunId,                                                          // A: RunId
            row.FormatTimestampUtc(),                                           // B: TimestampUtc
            row.FormatTimestampLocal(),                                         // C: TimestampLocal
            row.Sku,                                                            // D: SKU
            row.Hsin ?? string.Empty,                                           // E: HSIN
            row.SupplierName ?? string.Empty,                                   // F: SupplierName
            row.SupplierPriceToman?.ToString("F0") ?? string.Empty,             // G: SupplierPriceToman
            row.SupplierPriceRial > 0 ? row.SupplierPriceRial : string.Empty,   // H: SupplierPriceRial
            row.FormatCrawledAt(),                                              // I: CrawledAt
            row.TargetOriginalPriceRial > 0 ? row.TargetOriginalPriceRial : string.Empty, // J: TargetOriginalPrice
            row.TargetSpecialPriceRial > 0 ? row.TargetSpecialPriceRial : string.Empty,   // K: TargetSpecialPrice
            row.TargetStock,                                                    // L: TargetStock
            row.GuardVerdict,                                                   // M: GuardVerdict
            row.GuardReason ?? string.Empty,                                    // N: GuardReason
            row.DiffDetected,                                                   // O: DiffDetected
            row.RemoteOriginalPriceRial?.ToString("F0") ?? string.Empty,        // P: RemoteOriginalPrice
            row.RemoteSpecialPriceRial?.ToString("F0") ?? string.Empty,         // Q: RemoteSpecialPrice
            row.RemoteStock?.ToString() ?? string.Empty,                        // R: RemoteStock
            row.ReferenceCode ?? string.Empty,                                  // S: ReferenceCode
            row.ApiResult,                                                      // T: ApiResult
            row.ApiMessage ?? string.Empty,                                     // U: ApiMessage
            row.RetryCount,                                                     // V: RetryCount
            row.TokenRefreshed,                                                 // W: TokenRefreshed
            row.CategoryKey ?? string.Empty,                                    // X: CategoryKey
            row.AchievedMarginPercent?.ToString("F2") ?? string.Empty,          // Y: AchievedMarginPercent
            row.ErrorFlag                                                       // Z: ErrorFlag
        };
    }

    private async Task<(int written, int failed)> AppendBatchWithRetryAsync(
        List<IList<object>> rows, CancellationToken ct)
    {
        var retryDelay = InitialRetryDelay;

        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                var range = $"'{_sheetName}'!A:Z";
                var valueRange = new ValueRange
                {
                    Values = rows
                };

                var appendRequest = _sheetsService!.Spreadsheets.Values.Append(valueRange, _spreadsheetId, range);
                appendRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
                appendRequest.InsertDataOption = SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;

                await appendRequest.ExecuteAsync(ct);

                _logger.Debug("{Sink}: Appended {Count} rows successfully", Name, rows.Count);
                return (rows.Count, 0);
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                // P0 Fix: Only retry on explicit 429 (rate limit) - safe because request was rejected
                _logger.Warning("{Sink}: Rate limited (429). Attempt {Attempt}/{Max}. Waiting {Delay}s",
                    Name, attempt, MaxRetries, retryDelay.TotalSeconds);

                if (attempt < MaxRetries)
                {
                    await Task.Delay(retryDelay, ct);
                    retryDelay *= 2; // Exponential backoff
                }
                else
                {
                    _logger.Error("{Sink}: Batch failed after {Max} retries due to rate limiting", Name, MaxRetries);
                    return (0, rows.Count);
                }
            }
            catch (Google.GoogleApiException ex) when (
                ex.HttpStatusCode == System.Net.HttpStatusCode.InternalServerError ||
                ex.HttpStatusCode == System.Net.HttpStatusCode.BadGateway ||
                ex.HttpStatusCode == System.Net.HttpStatusCode.ServiceUnavailable ||
                ex.HttpStatusCode == System.Net.HttpStatusCode.GatewayTimeout)
            {
                // P0 Fix: Do NOT retry on 5xx - request may have partially succeeded
                // Retrying could cause duplicate rows in the sheet
                _logger.Error(ex,
                    "{Sink}: Batch append failed with {StatusCode}. NOT retrying to prevent potential duplicates. " +
                    "Manual verification of sheet may be required.",
                    Name, ex.HttpStatusCode);
                return (0, rows.Count);
            }
            catch (Exception ex)
            {
                // P0 Fix: Do NOT retry on unknown errors - we cannot prove idempotency
                _logger.Error(ex, "{Sink}: Batch append failed with unknown error. NOT retrying to prevent duplicates.", Name);
                return (0, rows.Count);
            }
        }

        return (0, rows.Count);
    }

    /// <summary>
    /// Ensures the TapsiShopQA sheet exists with proper headers.
    /// Call this once at startup or first run.
    /// </summary>
    public async Task EnsureHeadersAsync(CancellationToken ct = default)
    {
        if (_sheetsService == null)
        {
            _logger.Warning("{Sink}: Cannot ensure headers - service not initialized", Name);
            return;
        }

        try
        {
            // Check if sheet has content
            var range = $"'{_sheetName}'!A1:Z1";
            var request = _sheetsService.Spreadsheets.Values.Get(_spreadsheetId, range);
            var response = await request.ExecuteAsync(ct);

            if (response.Values != null && response.Values.Count > 0 && response.Values[0].Count > 0)
            {
                _logger.Debug("{Sink}: Headers already exist", Name);
                return;
            }

            // Write headers
            var headers = new List<object>
            {
                "RunId",                // A
                "TimestampUtc",         // B
                "TimestampLocal",       // C
                "SKU",                  // D
                "HSIN",                 // E
                "SupplierName",         // F
                "SupplierPriceToman",   // G
                "SupplierPriceRial",    // H
                "CrawledAt",            // I
                "TargetOriginalPrice",  // J
                "TargetSpecialPrice",   // K
                "TargetStock",          // L
                "GuardVerdict",         // M
                "GuardReason",          // N
                "DiffDetected",         // O
                "RemoteOriginalPrice",  // P
                "RemoteSpecialPrice",   // Q
                "RemoteStock",          // R
                "ReferenceCode",        // S
                "ApiResult",            // T
                "ApiMessage",           // U
                "RetryCount",           // V
                "TokenRefreshed",       // W
                "CategoryKey",          // X
                "AchievedMarginPercent",// Y
                "ErrorFlag"             // Z
            };

            var valueRange = new ValueRange
            {
                Values = new List<IList<object>> { headers }
            };

            var updateRequest = _sheetsService.Spreadsheets.Values.Update(valueRange, _spreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            await updateRequest.ExecuteAsync(ct);

            _logger.Information("{Sink}: Headers written to {Sheet}", Name, _sheetName);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "{Sink}: Failed to ensure headers", Name);
        }
    }
}
