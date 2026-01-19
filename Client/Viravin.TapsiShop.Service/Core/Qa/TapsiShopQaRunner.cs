using System.Diagnostics;
using Application.Persistence;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Core.Locking;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Runner for TapsiShopQA mode.
/// Reads inputs from Google Sheet, computes target prices/stock using DB pricing logic,
/// and writes outputs back in-place (no Tapsi API calls).
/// </summary>
public sealed class TapsiShopQaRunner : IDisposable
{
    private static readonly ILogger _logger = Log.ForContext<TapsiShopQaRunner>();

    private readonly TapsiShopQaOptions _options;
    private readonly ApplicationDbContext _dbContext;
    private readonly ITapsiPricingEngine _pricingEngine;
    private readonly ITapsiSupplierPriceProvider _supplierPriceProvider;
    private readonly ICategoryProfileResolver _categoryResolver;
    private readonly IRunLock _runLock;
    private readonly SheetsService? _sheetsService;

    private bool _disposed;

    public TapsiShopQaRunner(
        IOptions<TapsiShopQaOptions> options,
        ApplicationDbContext dbContext,
        ITapsiPricingEngine pricingEngine,
        ITapsiSupplierPriceProvider supplierPriceProvider,
        ICategoryProfileResolver categoryResolver,
        IRunLock runLock,
        SheetsService? sheetsService = null)
    {
        _options = options.Value;
        _dbContext = dbContext;
        _pricingEngine = pricingEngine;
        _supplierPriceProvider = supplierPriceProvider;
        _categoryResolver = categoryResolver;
        _runLock = runLock;
        _sheetsService = sheetsService ?? InitializeSheetsService();
    }

    /// <summary>
    /// Creates a TapsiShopQaRunner with full DI wiring.
    /// Used by Program.cs integration.
    /// </summary>
    public static TapsiShopQaRunner Create(
        IOptions<TapsiShopQaOptions> options,
        ApplicationDbContext dbContext,
        ITapsiPricingEngine pricingEngine,
        ITapsiSupplierPriceProvider supplierPriceProvider,
        ICategoryProfileResolver categoryResolver,
        IRunLock runLock)
    {
        return new TapsiShopQaRunner(
            options,
            dbContext,
            pricingEngine,
            supplierPriceProvider,
            categoryResolver,
            runLock);
    }

    private SheetsService? InitializeSheetsService()
    {
        var credPath = _options.CredentialsPath ?? GetDefaultCredentialsPath();

        if (!File.Exists(credPath))
        {
            _logger.Warning("TapsiShopQaRunner: Credentials file not found at {Path}", credPath);
            return null;
        }

        try
        {
            var credential = GoogleCredential
                .FromFile(credPath)
                .CreateScoped(SheetsService.Scope.Spreadsheets);

            return new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "VWare TapsiShopQA"
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "TapsiShopQaRunner: Failed to initialize Google Sheets service");
            return null;
        }
    }

    private static string GetDefaultCredentialsPath()
    {
        var paths = new[]
        {
            @"D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "google-credentials.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "credentials", "vware-gsheet-integration-2a92b1ad3771.json")
        };

        return paths.FirstOrDefault(File.Exists) ?? paths[0];
    }

    /// <summary>
    /// Executes the TapsiShopQA run.
    /// </summary>
    public async Task<TapsiShopQaRunSummary> RunAsync(CancellationToken ct = default)
    {
        var summary = new TapsiShopQaRunSummary
        {
            RunId = GenerateRunId(),
            StartedAtUtc = DateTime.UtcNow
        };

        var sw = Stopwatch.StartNew();

        try
        {
            // CRITICAL: Enforce QA mode - no API calls allowed
            if (_options.EnforceNoApiCalls)
            {
                TapsiApiGuard.SetMode(TapsiRunMode.QA);
            }

            _logger.Information("TapsiShopQA: Starting run {RunId}", summary.RunId);

            // Acquire run lock
            if (!await _runLock.TryAcquireAsync(ct))
            {
                _logger.Error("TapsiShopQA: Failed to acquire run lock. Another instance may be running.");
                throw new InvalidOperationException("Failed to acquire run lock. Another instance may be running.");
            }

            if (_sheetsService == null)
            {
                throw new InvalidOperationException("Google Sheets service not initialized. Check credentials.");
            }

            // Step 1: Ensure schema/headers
            if (_options.EnforceSchema)
            {
                await EnsureSchemaAsync(ct);
            }

            // Step 2: Read input rows
            var inputRows = await ReadInputRowsAsync(ct);
            summary.TotalRows = inputRows.Count;
            _logger.Information("TapsiShopQA: Read {Count} rows from sheet", summary.TotalRows);

            // Step 3: Filter enabled rows
            var enabledRows = inputRows
                .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.RowKey) &&
                           (!string.IsNullOrWhiteSpace(r.TapsiSku) || !string.IsNullOrWhiteSpace(r.TapsiProductId)))
                .ToList();
            summary.EnabledRows = enabledRows.Count;
            _logger.Information("TapsiShopQA: {Count} rows are enabled for processing", summary.EnabledRows);

            // Step 4: Process each row
            var processedRows = new List<TapsiShopQaProcessedRow>();

            foreach (var input in inputRows)
            {
                ct.ThrowIfCancellationRequested();

                TapsiShopQaOutputRow output;

                if (!input.Enabled || string.IsNullOrWhiteSpace(input.RowKey))
                {
                    output = TapsiShopQaOutputRow.CreateSkipped(summary.RunId, "Row disabled or missing RowKey");
                    output.ReferenceCode = $"{summary.RunId}:{input.TapsiSku ?? input.RowKey}:skip";
                }
                else if (string.IsNullOrWhiteSpace(input.TapsiSku) && string.IsNullOrWhiteSpace(input.TapsiProductId))
                {
                    output = TapsiShopQaOutputRow.CreateError(summary.RunId, "MISSING_SKU", "TapsiSKU or TapsiProductId required");
                    output.ReferenceCode = $"{summary.RunId}:{input.RowKey}:err";
                    summary.ErroredRows++;
                    summary.IncrementErrorFlag("MISSING_SKU");
                }
                else
                {
                    output = await ProcessRowAsync(input, summary.RunId, ct);
                    summary.ProcessedRows++;

                    if (output.Action == "Error")
                    {
                        summary.ErroredRows++;
                        summary.IncrementErrorFlag(output.ErrorFlag);
                    }
                    else if (output.GuardVerdict == "Allowed")
                    {
                        summary.AllowedRows++;
                    }
                    else
                    {
                        summary.BlockedRows++;
                        summary.IncrementGuardReason(output.GuardReasonCodes);
                    }
                }

                processedRows.Add(new TapsiShopQaProcessedRow { Input = input, Output = output });
            }

            // Step 5: Write outputs back to sheet (in-place batch update)
            var writeResult = await WriteOutputRowsAsync(processedRows, ct);
            summary.RowsWritten = writeResult.written;
            summary.RowsFailedWrite = writeResult.failed;

            sw.Stop();
            summary.CompletedAtUtc = DateTime.UtcNow;

            _logger.Information(
                "TapsiShopQA: Run {RunId} completed. Total={Total}, Enabled={Enabled}, Processed={Processed}, " +
                "Allowed={Allowed}, Blocked={Blocked}, Errors={Errors}, Written={Written}, Duration={Duration}ms",
                summary.RunId,
                summary.TotalRows,
                summary.EnabledRows,
                summary.ProcessedRows,
                summary.AllowedRows,
                summary.BlockedRows,
                summary.ErroredRows,
                summary.RowsWritten,
                sw.ElapsedMilliseconds);

            return summary;
        }
        catch (OperationCanceledException)
        {
            _logger.Warning("TapsiShopQA: Run {RunId} was cancelled", summary.RunId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "TapsiShopQA: Run {RunId} failed", summary.RunId);
            throw;
        }
        finally
        {
            _runLock.Release();
            summary.CompletedAtUtc = DateTime.UtcNow;
        }
    }

    private async Task EnsureSchemaAsync(CancellationToken ct)
    {
        try
        {
            var headerRange = TapsiShopQaSchema.GetHeaderRange(_options.SheetName);
            var request = _sheetsService!.Spreadsheets.Values.Get(_options.SpreadsheetId, headerRange);
            var response = await request.ExecuteAsync(ct);

            var expectedHeaders = TapsiShopQaSchema.GetHeaderRow();

            if (response.Values == null || response.Values.Count == 0 || response.Values[0].Count < expectedHeaders.Count)
            {
                _logger.Information("TapsiShopQA: Writing schema headers to {Sheet}", _options.SheetName);

                var valueRange = new ValueRange
                {
                    Values = new List<IList<object>> { expectedHeaders }
                };

                var updateRequest = _sheetsService.Spreadsheets.Values.Update(valueRange, _options.SpreadsheetId, headerRange);
                updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
                await updateRequest.ExecuteAsync(ct);

                _logger.Information("TapsiShopQA: Schema headers written successfully");
            }
            else
            {
                // Validate header order
                var actualHeaders = response.Values[0];
                var mismatches = new List<string>();

                for (int i = 0; i < Math.Min(expectedHeaders.Count, actualHeaders.Count); i++)
                {
                    if (!string.Equals(expectedHeaders[i]?.ToString(), actualHeaders[i]?.ToString(), StringComparison.OrdinalIgnoreCase))
                    {
                        mismatches.Add($"Column {TapsiShopQaSchema.ColumnIndexToLetter(i)}: expected '{expectedHeaders[i]}', got '{actualHeaders[i]}'");
                    }
                }

                if (mismatches.Count > 0)
                {
                    _logger.Warning("TapsiShopQA: Schema header mismatches detected: {Mismatches}", string.Join("; ", mismatches));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "TapsiShopQA: Failed to ensure schema headers");
        }
    }

    private async Task<List<TapsiShopQaInputRow>> ReadInputRowsAsync(CancellationToken ct)
    {
        var range = TapsiShopQaSchema.GetInputDataRange(_options.SheetName);
        var request = _sheetsService!.Spreadsheets.Values.Get(_options.SpreadsheetId, range);
        var response = await request.ExecuteAsync(ct);

        var rows = new List<TapsiShopQaInputRow>();

        if (response.Values == null || response.Values.Count == 0)
        {
            return rows;
        }

        for (int i = 0; i < response.Values.Count; i++)
        {
            var row = response.Values[i];

            // Skip empty rows
            if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0]?.ToString()))
            {
                continue;
            }

            var input = TapsiShopQaInputRow.Parse(row, i);
            rows.Add(input);
        }

        return rows;
    }

    private async Task<TapsiShopQaOutputRow> ProcessRowAsync(
        TapsiShopQaInputRow input,
        string runId,
        CancellationToken ct)
    {
        var output = new TapsiShopQaOutputRow
        {
            RunId = runId,
            Mode = "TapsiShopQA",
            ComputedAtUtc = DateTime.UtcNow,
            ReferenceCode = $"{runId}:{input.TapsiSku}:qa"
        };

        var guardReasons = new List<string>();
        var constraintsApplied = new List<string>();

        try
        {
            // Step 1: Validate input
            var validationErrors = input.Validate();
            if (validationErrors.Count > 0)
            {
                output.ErrorFlag = "VALIDATION_ERROR";
                output.NotesVWare = string.Join("; ", validationErrors);
                output.Action = "Error";
                output.GuardVerdict = "Blocked";
                output.GuardReasonCodes = "VALIDATION_ERROR";
                return output;
            }

            // Step 2: Resolve DB product key (mapping from TapsiSKU/ProductId)
            var dbProductKey = await ResolveDatabaseProductKeyAsync(input, ct);
            output.DbProductKey = dbProductKey;

            if (string.IsNullOrEmpty(dbProductKey))
            {
                guardReasons.Add("NO_DB_MAPPING");
                output.NotesVWare = "Could not resolve DB product key from TapsiSKU/ProductId";
            }

            // Step 3: Get supplier price from DB
            var supplierResult = await _supplierPriceProvider.GetSupplierPriceAsync(
                input.TapsiSku,
                null,
                ct);

            if (supplierResult == null || supplierResult.SupplierPriceRial <= 0)
            {
                guardReasons.Add("NO_SUPPLIER_PRICE");
                output.DbFreshnessVerdict = "Unknown";
                output.NotesVWare = (output.NotesVWare ?? "") + " No valid supplier price in DB.";
            }
            else
            {
                output.SupplierName = supplierResult.ChosenSupplierName;
                output.BuyPriceRial = (long)supplierResult.SupplierPriceRial;
                output.CrawlerSource = supplierResult.ChosenSupplierName;

                // Calculate crawl age
                // For now, set to 0 - would need crawl timestamp from DB
                output.CrawlAgeHours = 0;
                output.DbFreshnessVerdict = output.CrawlAgeHours <= _options.MaxCrawlAgeHours ? "Fresh" : "Stale";

                if (output.DbFreshnessVerdict == "Stale")
                {
                    guardReasons.Add("STALE_PRICE");
                }
            }

            // Step 4: Resolve category profile
            var categoryKey = input.PricingProfile ?? "default";
            var profile = _categoryResolver.Resolve(categoryKey) ?? _categoryResolver.Resolve(null);

            // Step 5: Build pricing input
            var pricingInput = new TapsiPricingInput
            {
                Hsin = input.Hsin,
                Sku = input.TapsiSku,
                CategoryKey = categoryKey,
                CategoryProfile = profile,
                ChosenSupplierName = supplierResult?.ChosenSupplierName ?? string.Empty,
                ChosenSupplierPriceToman = supplierResult?.ChosenPriceToman,
                SupplierPriceRial = supplierResult?.SupplierPriceRial ?? 0,
                Stock = _options.DefaultStock
            };

            // Step 6: Calculate pricing
            var pricingResult = _pricingEngine.Calculate(pricingInput);

            if (pricingResult == null)
            {
                guardReasons.Add("PRICING_FAILED");
                output.NotesVWare = (output.NotesVWare ?? "") + " Pricing calculation returned null.";
            }
            else
            {
                // Convert to Rial and normalize to multiple of 10
                var finalPriceRial = TapsiPriceNormalizer.ToLongRial(pricingResult.FinalPriceRial, _options.RoundingStepRial);
                var specialPriceRial = TapsiPriceNormalizer.ToLongRial(pricingResult.SpecialPriceRial, _options.RoundingStepRial);

                output.TargetBasePriceRial = finalPriceRial;
                output.TargetFinalPriceRial = finalPriceRial;
                output.TargetSpecialPriceRial = input.ForceSpecialPrice ? specialPriceRial : finalPriceRial;
                output.MarginPct = pricingResult.AchievedProfitPercent;
                output.RoundingRule = $"Step={_options.RoundingStepRial}";

                // Apply constraints
                if (input.PriceFloorRial.HasValue && output.TargetFinalPriceRial < input.PriceFloorRial.Value)
                {
                    output.TargetFinalPriceRial = input.PriceFloorRial.Value;
                    output.TargetBasePriceRial = input.PriceFloorRial.Value;
                    constraintsApplied.Add("FLOOR");
                }

                if (input.PriceCeilRial.HasValue && output.TargetFinalPriceRial > input.PriceCeilRial.Value)
                {
                    output.TargetFinalPriceRial = input.PriceCeilRial.Value;
                    output.TargetBasePriceRial = input.PriceCeilRial.Value;
                    constraintsApplied.Add("CEIL");
                }

                // Apply special price delta
                if (input.SpecialPriceDeltaRial.HasValue && output.TargetFinalPriceRial.HasValue)
                {
                    output.TargetSpecialPriceRial = output.TargetFinalPriceRial.Value - input.SpecialPriceDeltaRial.Value;
                    constraintsApplied.Add("SPECIAL_DELTA");
                }

                // Calculate margin and fees
                if (output.BuyPriceRial.HasValue && output.TargetFinalPriceRial.HasValue)
                {
                    output.MarginRial = output.TargetFinalPriceRial.Value - output.BuyPriceRial.Value;

                    var commissionRate = input.CommissionRate ?? (decimal)profile.CommissionRate;
                    output.FeeRial = (long)(output.TargetFinalPriceRial.Value * commissionRate / 100m);
                    output.NetPaymentRial = output.TargetFinalPriceRial.Value - output.FeeRial.Value;

                    if (output.BuyPriceRial > 0)
                    {
                        output.MarginPct = (decimal)(output.MarginRial.Value * 100m / output.BuyPriceRial.Value);
                    }

                    // Check minimum margin
                    if (input.MinMarginType == "Percent" && input.MinMarginValue.HasValue)
                    {
                        if (output.MarginPct < input.MinMarginValue.Value)
                        {
                            guardReasons.Add("MARGIN_BELOW_MIN");
                        }
                    }
                    else if (input.MinMarginType == "Rial" && input.MinMarginValue.HasValue)
                    {
                        if (output.MarginRial < (long)input.MinMarginValue.Value)
                        {
                            guardReasons.Add("MARGIN_BELOW_MIN");
                        }
                    }
                }
            }

            // Step 7: Determine stock
            output.TargetStock = guardReasons.Count == 0 ? _options.DefaultStock : _options.BlockedStock;

            // Step 8: Set guard verdict
            output.GuardVerdict = guardReasons.Count == 0 ? "Allowed" : "Blocked";
            output.GuardReasonCodes = guardReasons.Count > 0 ? string.Join("|", guardReasons) : null;
            output.ConstraintsApplied = constraintsApplied.Count > 0 ? string.Join("|", constraintsApplied) : null;

            // Step 9: Set action
            output.Action = output.GuardVerdict == "Allowed" ? "Update" : "Skip";

            return output;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "TapsiShopQA: Error processing row {RowKey}", input.RowKey);
            output.ErrorFlag = "PROCESSING_ERROR";
            output.NotesVWare = $"Exception: {ex.Message}";
            output.Action = "Error";
            output.GuardVerdict = "Blocked";
            output.GuardReasonCodes = "EXCEPTION";
            output.TargetStock = 0;
            return output;
        }
    }

    private async Task<string?> ResolveDatabaseProductKeyAsync(
        TapsiShopQaInputRow input,
        CancellationToken ct)
    {
        // Try to find product by SKU or VendorKey in the database
        // Uses MarketplaceListings for Tapsi marketplace mappings

        try
        {
            // Try by TapsiSKU exact match
            if (!string.IsNullOrWhiteSpace(input.TapsiSku))
            {
                var listing = await _dbContext.MarketplaceListings
                    .Where(ml => ml.Sku == input.TapsiSku || ml.ExternalId == input.TapsiSku)
                    .Select(ml => ml.VendorKey)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrEmpty(listing))
                {
                    return listing;
                }
            }

            // Try by TapsiProductId
            if (!string.IsNullOrWhiteSpace(input.TapsiProductId))
            {
                var listingByProductId = await _dbContext.MarketplaceListings
                    .Where(ml => ml.ExternalId == input.TapsiProductId)
                    .Select(ml => ml.VendorKey)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrEmpty(listingByProductId))
                {
                    return listingByProductId;
                }
            }

            // Fallback: Try by HSIN in VWareProductVariant (VariantKey)
            if (!string.IsNullOrWhiteSpace(input.Hsin))
            {
                var variant = await _dbContext.VWareProductVariants
                    .Where(v => v.VariantKey == input.Hsin)
                    .Select(v => v.Product!.VendorKey)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrEmpty(variant))
                {
                    return variant;
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "TapsiShopQA: Error resolving DB product key for {Sku}", input.TapsiSku);
            return null;
        }
    }

    private async Task<(int written, int failed)> WriteOutputRowsAsync(
        List<TapsiShopQaProcessedRow> rows,
        CancellationToken ct)
    {
        if (_sheetsService == null || rows.Count == 0)
        {
            return (0, rows.Count);
        }

        int written = 0;
        int failed = 0;

        // Build batch update request
        var updateData = new List<ValueRange>();

        foreach (var row in rows)
        {
            var range = TapsiShopQaSchema.GetOutputRangeForRow(_options.SheetName, row.Input.SheetRowIndex);
            var values = row.Output.ToSheetRow();

            updateData.Add(new ValueRange
            {
                Range = range,
                Values = new List<IList<object>> { values }
            });
        }

        // Batch in chunks
        for (int i = 0; i < updateData.Count; i += _options.WriteBatchSize)
        {
            ct.ThrowIfCancellationRequested();

            var batch = updateData.Skip(i).Take(_options.WriteBatchSize).ToList();

            try
            {
                var batchUpdateRequest = new BatchUpdateValuesRequest
                {
                    ValueInputOption = "USER_ENTERED",
                    Data = batch
                };

                var request = _sheetsService.Spreadsheets.Values.BatchUpdate(batchUpdateRequest, _options.SpreadsheetId);
                await request.ExecuteAsync(ct);

                written += batch.Count;

                // Update sink status for written rows
                foreach (var rowData in batch)
                {
                    var idx = updateData.IndexOf(rowData);
                    if (idx >= 0 && idx < rows.Count)
                    {
                        rows[idx].Output.QaSinkStatus = "Written";
                    }
                }

                _logger.Debug("TapsiShopQA: Wrote batch of {Count} rows", batch.Count);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "TapsiShopQA: Failed to write batch of {Count} rows", batch.Count);
                failed += batch.Count;

                // Update sink status for failed rows
                foreach (var rowData in batch)
                {
                    var idx = updateData.IndexOf(rowData);
                    if (idx >= 0 && idx < rows.Count)
                    {
                        rows[idx].Output.QaSinkStatus = "Failed";
                        rows[idx].Output.QaSinkMessage = ex.Message;
                    }
                }
            }
        }

        return (written, failed);
    }

    private static string GenerateRunId()
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return $"QA-{timestamp}-{suffix}";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _sheetsService?.Dispose();
    }
}
